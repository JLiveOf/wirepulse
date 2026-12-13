import AppKit
import Foundation
import SwiftUI

struct LyricLine {
 let start: Double
 let end: Double
 let text: String
 let words: [LyricWord]
}

struct LyricWord: Equatable {
 let start: Double
 let end: Double
 let text: String
 func progress(at time:Double)->Double {min(1,max(0,(time-start)/(end-start)))}
}

struct SongLyrics {
 var lines: [LyricLine] = []
 var timed = false
 var instrumental = false
 var needsToken = false

 static func lrc(_ text: String) -> [LyricLine] {
  let pattern = try! NSRegularExpression(pattern:#"\[(\d{1,4}):([0-5]\d(?:[.,:]\d{1,3})?)\]"#)
  let source = text as NSString
  let offset = try! NSRegularExpression(pattern:#"(?im)^\[offset:([+-]?\d+)\]"#)
  let adjustment = offset.firstMatch(in:text,range:NSRange(location:0,length:source.length))
    .flatMap { Int32(source.substring(with:$0.range(at:1))) }.map { Double($0)/1000 } ?? 0
  let parsed = text.split(whereSeparator: \.isNewline).flatMap { row -> [LyricLine] in
   let row = String(row), source = row as NSString
   let matches = pattern.matches(in:row,range:NSRange(location:0,length:source.length))
   guard let last = matches.last else {return []}
   let body = source.substring(from:NSMaxRange(last.range)).trimmingCharacters(in:.whitespaces)
   return matches.compactMap { match in
    guard let minutes=Double(source.substring(with:match.range(at:1))),
          let seconds=Double(source.substring(with:match.range(at:2)).replacingOccurrences(of:":",with:".").replacingOccurrences(of:",",with:".")),
          minutes.isFinite,seconds.isFinite else {return nil}
    return LyricLine(start:max(0,minutes*60+seconds+adjustment),end:.infinity,text:body,words:[])
   }
  }.sorted { $0.start < $1.start }
  var stamps=[LyricLine]()
  for cue in parsed {
   if stamps.last?.start == cue.start { stamps.removeLast() }
   stamps.append(cue)
  }
  return stamps.indices.compactMap { index in
   let line=stamps[index]
   guard !line.text.isEmpty else {return nil}
   let next=index+1<stamps.count ? stamps[index+1] : nil
   let end=next?.text.isEmpty == true ? next!.start : line.end
   return LyricLine(start:line.start,end:end,text:line.text,words:line.words)
  }

 }
}

actor LyricsService {
 static let shared = LyricsService()
 private var retryAfter = Date.distantPast
 private var cache: [String:SongLyrics] = [:]

 func load(provider:String,title:String,artist:String,album:String,duration:Double,ciderURL:String,token:String,appID:String,trackID:String) async -> SongLyrics {
  if provider == "Cider" {
   return await cider(address:ciderURL,token:token,trackID:trackID)
  }
  guard ProcessInfo.processInfo.environment["WIREPULSE_DISABLE_LRCLIB"] != "1" else{return .init()}
  guard ["Spotify","Apple Music"].contains(provider),!title.isEmpty,!artist.isEmpty else {return .init()}
  let key=[provider,title,artist,album,String(duration),appID].joined(separator:"\u{1f}")
  if let cached=cache[key] {return cached}
  guard Date() >= retryAfter else {return .init()}
  let params=[URLQueryItem(name:"track_name",value:title),URLQueryItem(name:"artist_name",value:artist)]
  var candidates=[[String:Any]]()
  if duration.isFinite,duration>0,
     let record=await lrclib("get",params+[.init(name:"album_name",value:album),
      .init(name:"duration",value:String(format:"%.0f",duration))],appID:appID) as? [String:Any],
     matches(record,title:title,artist:artist,duration:duration) {
   candidates=[record]
  }
  if candidates.isEmpty, Date() >= retryAfter,
     let records=await lrclib("search",params,appID:appID) as? [[String:Any]] {
   candidates=records.filter {matches($0,title:title,artist:artist,duration:duration)}
   candidates.sort {
    let left=normalized($0["albumName"] as? String) == normalized(album)
    let right=normalized($1["albumName"] as? String) == normalized(album)
    if left != right {return left}
    return abs(($0["duration"] as? Double ?? 0)-duration)<abs(($1["duration"] as? Double ?? 0)-duration)
   }
  }
  guard let record=candidates.first else {return .init()}
  let lines=SongLyrics.lrc(record["syncedLyrics"] as? String ?? "")
  let plain=(record["plainLyrics"] as? String ?? "").trimmingCharacters(in:.whitespacesAndNewlines)
  let result=SongLyrics(lines:lines.isEmpty && !plain.isEmpty ? [.init(start:0,end:.infinity,text:plain,words:[])] : lines,
    timed:!lines.isEmpty,instrumental:record["instrumental"] as? Bool == true)
  if cache.count >= 64 {cache.removeAll(keepingCapacity:true)}
  cache[key]=result
  return result
 }

 private func normalized(_ value:String?) -> String {
  (value ?? "").folding(options:[.caseInsensitive,.diacriticInsensitive],locale:Locale(identifier:"en_US_POSIX"))
   .split { !$0.isLetter && !$0.isNumber }.joined(separator:" ")
 }

 private func matches(_ record:[String:Any],title:String,artist:String,duration:Double)->Bool {
  let candidate=normalized(record["artistName"] as? String),expected=normalized(artist)
  return normalized(record["trackName"] as? String)==normalized(title)
   && (candidate==expected || candidate.hasPrefix(expected+" "))
   && (duration<=0 || abs((record["duration"] as? Double ?? 0)-duration)<=3)
 }

 private func lrclib(_ method:String,_ params:[URLQueryItem],appID:String) async -> Any? {
  var address=URLComponents()
  address.scheme="https";address.host="lrclib.net";address.path="/api/"+method;address.queryItems=params
  guard let url=address.url,!Task.isCancelled else {return nil}
  var request=URLRequest(url:url,timeoutInterval:8)
  request.setValue("WirePulse (https://github.com/JLiveOf/wirepulse)",forHTTPHeaderField:"User-Agent")
  if !appID.isEmpty, appID.utf8.count<=256, appID.utf8.allSatisfy({$0>32 && $0<127}) {
   request.setValue(appID,forHTTPHeaderField:"Lrclib-App-Id")
  }
  guard let (data,response)=try? await URLSession.shared.data(for:request),
        let response=response as? HTTPURLResponse else {return nil}
  if response.statusCode==429 {
   let value=response.value(forHTTPHeaderField:"Retry-After") ?? ""
   let parser=DateFormatter()
   parser.locale=Locale(identifier:"en_US_POSIX")
   parser.dateFormat="EEE, dd MMM yyyy HH:mm:ss z"
   retryAfter=Double(value).flatMap{$0.isFinite ? Date().addingTimeInterval(max(0,$0)) : nil}
    ?? parser.date(from:value) ?? Date().addingTimeInterval(60)
  }
  guard response.statusCode==200,data.count<1_000_000 else {return nil}
  return try? JSONSerialization.jsonObject(with:data)
 }

 func cider(address:String,token:String,trackID:String) async -> SongLyrics {
  guard !token.isEmpty else {return .init(needsToken:true)}
  let allowed=CharacterSet.alphanumerics.union(CharacterSet(charactersIn:"-._~"))
  guard !trackID.isEmpty,trackID != ".",trackID != "..",trackID != "current",
        let encodedID=trackID.addingPercentEncoding(withAllowedCharacters:allowed),
        let host=URL(string:address),host.scheme=="http",
        ["127.0.0.1","localhost","[::1]","::1"].contains(host.host ?? "") else {return .init()}
  let session=URLSession(configuration:.ephemeral,delegate:CiderReader(),delegateQueue:nil)
  defer {session.finishTasksAndInvalidate()}
  func fetch(_ suffix:String,timeout:TimeInterval) async -> (Int,[String:Any]?) {
   guard !Task.isCancelled,
         let url=URL(string:"/api/v2/lyrics/"+suffix+"?words=true",relativeTo:host) else {return (0,nil)}
   var request=URLRequest(url:url,timeoutInterval:timeout)
   request.setValue(token,forHTTPHeaderField:"apptoken")
   guard let (bytes,result)=try? await session.data(for:request),
         let response=result as? HTTPURLResponse else {return (0,nil)}
   guard response.statusCode==200,bytes.count<1_000_000,
         let object=(try? JSONSerialization.jsonObject(with:bytes)) as? [String:Any] else {
    return (response.statusCode,nil)
   }
   return (response.statusCode,object["data"] as? [String:Any])
  }

  let (currentStatus,current)=await fetch("current",timeout:2)
  if [401,403].contains(currentStatus) {return .init(needsToken:true)}
  let data:[String:Any]
  if let current,CiderReader.trackID(current["id"])==trackID,
     current["instrumental"] as? Bool == true || (current["lines"] as? [Any])?.isEmpty == false {
   data=current
  } else {
   let (status,result)=await fetch(encodedID,timeout:60)
   if [401,403].contains(status) {return .init(needsToken:true)}
   guard let result else {return .init()}
   data=result
  }
  guard !Task.isCancelled else {return .init()}
  let timing=(data["source"] as? [String:Any])?["timingType"] as? String
  var hasTiming=timing != "None"
  let lines=(data["lines"] as? [[String:Any]] ?? []).compactMap { line -> LyricLine? in
   guard line["empty"] as? Bool != true,line["isBackground"] as? Bool != true,
         let text=line["text"] as? String,!text.trimmingCharacters(in:.whitespacesAndNewlines).isEmpty else {return nil}
   let words=(line["words"] as? [[String:Any]] ?? []).compactMap { word -> LyricWord? in
    guard let text=(word["text"] ?? word["word"]) as? String, let start=word["start"] as? Double,let end=word["end"] as? Double,
          start.isFinite,end.isFinite,end>start else {return nil}
    return LyricWord(start:start,end:end,text:text)
   }
   let start=line["start"] as? Double ?? words.map{$0.start}.min() ?? .nan
   let end=line["end"] as? Double ?? .infinity
   if !start.isFinite {hasTiming=false}
   return LyricLine(start:start.isFinite ? start : 0,end:end>=start ? end : .infinity,text:text,words:words)
  }.sorted { $0.start < $1.start }
  return SongLyrics(lines:lines,timed:hasTiming,instrumental:data["instrumental"] as? Bool == true)
 }
}

struct LyricMotion {
 enum Content {
  case lyric(LyricLine)
  case gap
 }
 struct Row {
  let start:Double
  let content:Content
 }
 let rows:[Row]
 let songEnd:Double

 init(lines:[LyricLine],duration:Double) {
  var rows=[Row]()
  if let first=lines.first,first.start>0 {
   rows.append(Row(start:0,content:.gap))
  }
  for (index,line) in lines.enumerated() {
   rows.append(Row(start:line.start,content:.lyric(line)))
   let following=index+1<lines.count ? lines[index+1].start : (duration>0 ? duration : .infinity)
   if line.end.isFinite,following-line.end>=0.45 {
    rows.append(Row(start:max(line.start,line.end),content:.gap))
   }
  }
  self.rows=rows
  songEnd=duration>0 ? duration : .infinity
 }

 func position(at elapsed:Double)->(row:Int,focus:Double) {
  var low=0, high=rows.count
  while low<high {
   let mid=low+(high-low)/2
   if rows[mid].start<=elapsed { low=mid+1 } else { high=mid }
  }
  let row=max(0,low-1)
  guard row>0 else {return (row,0)}
  let remaining=row+1<rows.count ? rows[row+1].start-rows[row].start : songEnd-rows[row].start
  guard remaining>0.08 else { return (row,Double(row)) }
  let duration=min(0.42,remaining*0.4)
  let t=min(1,max(0,(elapsed-rows[row].start)/duration))
  let eased=1-pow(1-t,3)
  return (row,Double(row-1)+eased)
 }
}

private final class LyricTextLayout {
 struct Key: Hashable {
  let text:String
  let width:CGFloat
  let height:CGFloat
  let font:String
  let size:Double
  let italic:Bool
  let alignment:String
 }

 private let storage:NSTextStorage
 private let manager:NSLayoutManager
 private let container:NSTextContainer
 private let range:NSRange
 private let origin:CGPoint
 private var cachedWords:[LyricWord]=[]
 private var spans:[(NSRange,LyricWord)]=[]
 private var rectangles:[NSRange:[CGRect]]=[:]


 init(_ key:Key) {
  let paragraph=NSMutableParagraphStyle()
  paragraph.alignment=key.alignment=="left" ? .left : key.alignment=="right" ? .right : .center
  paragraph.lineBreakMode = .byWordWrapping
  let storage=NSTextStorage()
  let manager=NSLayoutManager()
  let container=NSTextContainer(containerSize:CGSize(width:key.width,height:CGFloat.greatestFiniteMagnitude))
  container.lineFragmentPadding=0
  manager.addTextContainer(container)
  storage.addLayoutManager(manager)
  func format(_ size:CGFloat)->CGRect {
   var font=NSFont.systemFont(ofSize:size,weight:.semibold)
   if key.font != "System",let custom=NSFont(name:key.font,size:size) {
    font=NSFontManager.shared.convert(custom,toHaveTrait:.boldFontMask)
   }
   if key.italic {font=NSFontManager.shared.convert(font,toHaveTrait:.italicFontMask)}
   storage.setAttributedString(NSAttributedString(string:key.text,attributes:[
    .font:font,.paragraphStyle:paragraph,.foregroundColor:NSColor.white
   ]))
   manager.ensureLayout(for:container)
   return manager.usedRect(for:container)
  }
  let used:CGRect
  if key.size>0 {
   used=format(key.size)
  } else {
   var low:CGFloat=0.25,high=max(low,min(120,key.height*0.92*0.74))
   for _ in 0..<12 {
    let candidate=(low+high)/2
    let measured=format(candidate)
    if measured.height<=key.height*0.92 && measured.width<=key.width+0.1 {low=candidate}
    else {high=candidate}
   }
   used=format(low)
  }
  self.storage=storage
  self.manager=manager
  self.container=container
  range=manager.glyphRange(for:container)
  origin=CGPoint(x:0,y:(key.height-used.height)/2-used.minY)
 }

 func draw(_ context:CGContext,line:LyricLine,elapsed:Double?) {
  NSGraphicsContext.saveGraphicsState()
  NSGraphicsContext.current=NSGraphicsContext(cgContext:context,flipped:true)
  defer { NSGraphicsContext.restoreGraphicsState() }
  func paint() {manager.drawGlyphs(forGlyphRange:range,at:origin)}
  guard let elapsed,!line.words.isEmpty else {paint();return}
  if cachedWords != line.words {
   cachedWords=line.words
   spans.removeAll(keepingCapacity:true)
   let text=line.text as NSString
   var cursor=0
   for word in line.words {
    let token=word.text.trimmingCharacters(in:.whitespacesAndNewlines)
    guard !token.isEmpty else {continue}
    let span=text.range(of:token,options:.caseInsensitive,range:NSRange(location:cursor,length:text.length-cursor))
    guard span.location != NSNotFound else {continue}
    cursor=NSMaxRange(span)
    spans.append((span,word))
   }
  }
  if spans.allSatisfy({elapsed >= $0.1.end}) {paint();return}
  context.saveGState()
  context.setAlpha(0.45)
  paint()
  context.restoreGState()
  var complete=0, prefix=true
  for (span,word) in spans {
   if prefix && elapsed>=word.end {complete=NSMaxRange(span);continue}
   if prefix && elapsed>word.start {complete=span.location}
   prefix=false
   if elapsed>word.start {fill(span,progress:word.progress(at:elapsed))}
  }
  if complete>0 {fill(NSRange(location:0,length:complete),progress:1)}

  func fill(_ characters:NSRange,progress:Double) {
   var rects=rectangles[characters] ?? []
   if rects.isEmpty {
   let glyphs=manager.glyphRange(forCharacterRange:characters,actualCharacterRange:nil)
   manager.enumerateEnclosingRects(forGlyphRange:glyphs,withinSelectedGlyphRange:NSRange(location:NSNotFound,length:0),in:container){ rect,_ in
    rects.append(rect.offsetBy(dx:self.origin.x,dy:self.origin.y))
   }
   if rectangles.count>=128 {rectangles.removeAll(keepingCapacity:true)}
   rectangles[characters]=rects
   }
   var remaining=rects.reduce(0){$0+$1.width}*progress
   guard remaining>0 else {return}
   let clip=CGMutablePath()
   for rect in rects {
    let width=min(rect.width,remaining)
    if width<=0 {break}
    clip.addRect(CGRect(x:rect.minX,y:rect.minY,width:width,height:rect.height))
    remaining-=width
   }
   context.saveGState()
   context.addPath(clip)
   context.clip()
   paint()
   context.restoreGState()
  }
 }
}

@MainActor private final class LyricLayoutCache {
 static let shared = LyricLayoutCache()
 private var layouts:[LyricTextLayout.Key:LyricTextLayout]=[:]
 func layout(_ key:LyricTextLayout.Key)->LyricTextLayout {
  if let layout=layouts[key] {return layout}
  if layouts.count>=24 {layouts.removeAll(keepingCapacity:true)}
  let layout=LyricTextLayout(key)
  layouts[key]=layout
  return layout
 }
}

final class LyricPlayback: ObservableObject {
 @Published var suspended = false
}

struct SceneLyricsView: View {
 @ObservedObject var media:NowPlaying
 @ObservedObject var config:Configuration
 @ObservedObject var playback: LyricPlayback
 let item:SceneItem
 @AppStorage("lrclibAppID") private var appID=""
 @State private var lyrics=SongLyrics()
 @State private var motion=LyricMotion(lines:[],duration:0)
 @State private var loadedKey:[String]?
 private var gradient:GradientSpec {item.gradients["color"] ?? GradientSpec()}
 static let tokenInstructions="En Cider, abre Connectivity, activa la API local y crea un token con permisos Playback y Lyrics. Pégalo en WirePulse → Conexiones de terceros."

 private var requestKey:[String] {
  [media.provider,media.title,media.artist,media.album,String(media.duration.rounded()),media.ciderTrackID,config.ciderURL,config.ciderToken,appID]
 }

 var body:some View {
  let key=requestKey
  return GeometryReader { geometry in
   let supported = media.title.isEmpty || ["Cider","Spotify","Apple Music"].contains(media.provider)
   let synced = supported && media.hasPosition && loadedKey == key && lyrics.timed && !lyrics.lines.isEmpty && !lyrics.instrumental && !lyrics.needsToken
   let hidden = supported && (loadedKey != key ? media.title.isEmpty : (!lyrics.needsToken && item.hideMissingLyrics && (lyrics.instrumental || lyrics.lines.isEmpty)))
   DisplayFrames(active: !playback.suspended && !config.paused && !hidden && ((media.playing && synced) || gradient.isMoving)) { frame in
    let ink=gradient.shape(NSColor(hex:item.color),at:frame)
    let size=item.textSize>0 ? item.textSize : max(8,min(geometry.size.height*0.155,geometry.size.width*0.075))
    Group {
     if !supported {
      Text(L10n.text("La letra solo es compatible con Cider, Spotify y Apple Music"))
     } else if loadedKey != key {
      if !media.title.isEmpty {Text(L10n.text("Buscando letra…"))}
     } else if lyrics.needsToken {
      Text(L10n.text(Self.tokenInstructions))
     } else if lyrics.instrumental {
      if !item.hideMissingLyrics {
       Text(L10n.text("Canción instrumental"))
      }
     } else if lyrics.lines.isEmpty {
      if !item.hideMissingLyrics {Text(L10n.text("Letra no encontrada"))}
     } else if !lyrics.timed {
      Text(L10n.text("Estos lyrics no tienen seguimiento"))
     } else if media.hasPosition {
      timedLines(elapsed:media.elapsed(),viewport:geometry.size,ink:ink)
     }
    }
    .font(.system(size:size)).minimumScaleFactor(0.25).multilineTextAlignment(.center)
    .foregroundStyle(ink)
    .frame(maxWidth:.infinity,maxHeight:.infinity).clipped()
   }
  }.task(id:key) {
   lyrics=SongLyrics()
   motion=LyricMotion(lines:[],duration:0)
   let value=await LyricsService.shared.load(provider:media.provider,title:media.title,artist:media.artist,
    album:media.album,duration:media.duration,ciderURL:config.ciderURL,token:config.ciderToken,appID:appID,trackID:media.ciderTrackID)
   if !Task.isCancelled && key==requestKey {
    motion=LyricMotion(lines:value.lines,duration:media.duration)
    lyrics=value
    loadedKey=key
   }
  }
 }

 private func timedLines(elapsed:Double,viewport:CGSize,ink:AnyShapeStyle)->some View {
  let position=motion.position(at:elapsed)
  let focus=position.focus
  let spacing=viewport.height/3
  let nearby=max(0,position.row-2)..<min(motion.rows.count,position.row+2)
  return ZStack {
   ForEach(nearby,id:\.self) { index in
    let row=motion.rows[index]
    let distance=abs(Double(index)-focus)
    let emphasis=max(0,1-distance)
    let fade=distance<=1 ? 0.47+0.53*emphasis : 0.47*max(0,2-distance)
    Group {
     switch row.content {
     case .gap:
      let radius=min(11,max(2,spacing*0.047))
      HStack(spacing:radius*1.2) {
       ForEach(0..<3) { dot in
        let wave=(1+sin(max(0,elapsed-row.start)*5.5-Double(dot)*1.2))/2
        Circle().fill(ink).frame(width:radius*2,height:radius*2).opacity(0.48+0.52*wave*wave)
       }
      }.accessibilityHidden(true)
     case .lyric(let line):
      let width=viewport.width*0.94
      if width>0 && spacing>0 {
       let layout=LyricLayoutCache.shared.layout(.init(text:line.text,width:width,height:spacing,font:item.font,
        size:item.textSize,italic:item.textItalic,alignment:item.textAlign))
       Rectangle().fill(ink).mask {
        Canvas { context,_ in
         context.withCGContext {
          layout.draw($0,line:line,elapsed:index==position.row ? elapsed:nil)
         }
        }
       }.frame(width:width,height:spacing)
        .accessibilityLabel(Text(line.text))
      }
     }
    }
    .scaleEffect(0.86+0.14*emphasis)
    .opacity(index==position.row ? 1 : fade)
    .offset(y:(Double(index)-focus)*spacing)
   }
  }
  .transaction { transaction in
   transaction.animation=nil
   transaction.disablesAnimations=true
  }
  .frame(width:viewport.width,height:viewport.height)
  .clipped()
 }
}
