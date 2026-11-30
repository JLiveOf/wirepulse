import Foundation
import SwiftUI

struct LyricLine {
 let start: Double
 let end: Double
 let text: String
 let words: [LyricWord]
}

struct LyricWord {
 let start: Double
 let end: Double
 let text: String
}

struct SongLyrics {
 var lines: [LyricLine] = []
 var timed = false
 var instrumental = false
 var needsToken = false

 static func lrc(_ text: String) -> [LyricLine] {
  let pattern = try! NSRegularExpression(pattern:#"\[(\d+):(\d{2}(?:[.\:]\d+)?)\]"#)
  let stamps = text.split(whereSeparator: \.isNewline).flatMap { row -> [LyricLine] in
   let row = String(row), source = row as NSString
   let matches = pattern.matches(in:row,range:NSRange(location:0,length:source.length))
   guard let last = matches.last else {return []}
   let body = source.substring(from:NSMaxRange(last.range)).trimmingCharacters(in:.whitespaces)
   return matches.compactMap { match in
    guard let minutes=Double(source.substring(with:match.range(at:1))),
          let seconds=Double(source.substring(with:match.range(at:2)).replacingOccurrences(of:":",with:".")),
          minutes.isFinite,seconds.isFinite else {return nil}
    return LyricLine(start:minutes*60+seconds,end:.infinity,text:body,words:[])
   }
  }.sorted { $0.start < $1.start }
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

 func load(provider:String,title:String,artist:String,album:String,duration:Double,ciderURL:String,token:String,appID:String) async -> SongLyrics {
  if provider == "Cider" {
   return await cider(address:ciderURL,token:token)
  }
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

 private func cider(address:String,token:String) async -> SongLyrics {
  guard !token.isEmpty else {return .init(needsToken:true)}
  guard let host=URL(string:address),host.scheme=="http",
        ["127.0.0.1","localhost","[::1]","::1"].contains(host.host ?? ""),
        let url=URL(string:"/api/v2/lyrics/current?words=true",relativeTo:host) else {return .init()}
  let session=URLSession(configuration:.ephemeral,delegate:CiderReader(),delegateQueue:nil)
  defer {session.finishTasksAndInvalidate()}
  var request=URLRequest(url:url,timeoutInterval:5)
  request.setValue(token,forHTTPHeaderField:"apptoken")
  guard let (bytes,result)=try? await session.data(for:request),
        let response=result as? HTTPURLResponse else {return .init()}
  if [401,403].contains(response.statusCode) {return .init(needsToken:true)}
  guard response.statusCode==200,bytes.count<1_000_000,
        let object=(try? JSONSerialization.jsonObject(with:bytes)) as? [String:Any],
        let data=object["data"] as? [String:Any] else {return .init()}
  let timing=(data["source"] as? [String:Any])?["timingType"] as? String
  let lines=(data["lines"] as? [[String:Any]] ?? []).compactMap { line -> LyricLine? in
   guard line["empty"] as? Bool != true,line["isBackground"] as? Bool != true,
         let text=line["text"] as? String,!text.trimmingCharacters(in:.whitespacesAndNewlines).isEmpty else {return nil}
   let words=(line["words"] as? [[String:Any]] ?? []).compactMap { word -> LyricWord? in
    guard let text=(word["text"] ?? word["word"]) as? String, let start=word["start"] as? Double,let end=word["end"] as? Double,
          start.isFinite,end.isFinite,end>start else {return nil}
    return LyricWord(start:start,end:end,text:text)
   }
   return LyricLine(start:line["start"] as? Double ?? 0,end:line["end"] as? Double ?? .infinity,text:text,words:words)
  }.sorted { $0.start < $1.start }
  return SongLyrics(lines:lines,timed:timing != "None",instrumental:data["instrumental"] as? Bool == true)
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

 init(lines:[LyricLine],duration:Double) {
  var rows=[Row]()
  if let first=lines.first,first.start>0 {
   rows.append(Row(start:0,content:.gap))
  }
  for (index,line) in lines.enumerated() {
   rows.append(Row(start:line.start,content:.lyric(line)))
   let following=index+1<lines.count ? lines[index+1].start : duration
   if line.end.isFinite,following-line.end>=0.45 {
    rows.append(Row(start:max(line.start,line.end),content:.gap))
   }
  }
  self.rows=rows
 }

 func position(at elapsed:Double,transition:Double=0.42)->(row:Int,focus:Double) {
  let row=rows.lastIndex {$0.start<=elapsed} ?? 0
  guard row>0 else {return (row,0)}
  let remaining=row+1<rows.count ? rows[row+1].start-rows[row].start : 0.52
  let duration=min(transition,max(0.001,remaining))
  let t=min(1,max(0,(elapsed-rows[row].start)/duration))
  let eased=t*t*(3-2*t)
  return (row,Double(row-1)+eased)
 }
}

struct SceneLyricsView: View {
 @ObservedObject var media:NowPlaying
 @ObservedObject var config:Configuration
 let item:SceneItem
 @AppStorage("lrclibAppID") private var appID=""
 @State private var lyrics=SongLyrics()
 @State private var motion=LyricMotion(lines:[],duration:0)
 @State private var loading=false
 private var ink:AnyShapeStyle {(item.gradients["color"] ?? GradientSpec()).shape(NSColor(hex:item.color))}
 static let tokenInstructions="En Cider, abre Connectivity, activa la API local y crea un token con permisos Playback y Lyrics. Pégalo en WirePulse → Conexiones de terceros."

 var body:some View {
  GeometryReader { geometry in
   TimelineView(.animation(paused:!media.playing)) { _ in
    let size=item.textSize>0 ? item.textSize : max(8,min(geometry.size.height*0.155,geometry.size.width*0.075))
    let elapsed=media.elapsed()
    Group {
     if !media.title.isEmpty && !["Cider","Spotify","Apple Music"].contains(media.provider) {
      Text(L10n.text("La letra solo es compatible con Cider, Spotify y Apple Music"))
     } else if loading {
      Text(L10n.text("Buscando letra…"))
     } else if lyrics.needsToken {
      Text(L10n.text(Self.tokenInstructions))
     } else if lyrics.instrumental {
      if !item.hideMissingLyrics {
       Text(L10n.text("Canción instrumental"))
      }
     } else if lyrics.lines.isEmpty {
      if !item.hideMissingLyrics {Text(L10n.text("Letra no encontrada"))}
     } else if !lyrics.timed {
      Text(lyrics.lines.map(\.text).joined(separator:"\n")).frame(maxWidth:geometry.size.width*0.94)
     } else {
      timedLines(elapsed:elapsed,size:size,viewport:geometry.size)
     }
    }
    .font(.system(size:size)).minimumScaleFactor(0.25).multilineTextAlignment(.center)
    .foregroundStyle(ink)
    .frame(maxWidth:.infinity,maxHeight:.infinity).clipped()
   }
  }.task(id:[media.provider,media.title,media.artist,media.album,config.ciderURL,config.ciderToken,appID]) {
   loading = !media.title.isEmpty && ["Cider","Spotify","Apple Music"].contains(media.provider)
   lyrics=SongLyrics()
   motion=LyricMotion(lines:[],duration:0)
   let value=await LyricsService.shared.load(provider:media.provider,title:media.title,artist:media.artist,
    album:media.album,duration:media.duration,ciderURL:config.ciderURL,token:config.ciderToken,appID:appID)
   if !Task.isCancelled {
    loading=false
    motion=LyricMotion(lines:value.lines,duration:media.duration)
    lyrics=value
   }
  }
 }

 private func highlighted(_ line:LyricLine,elapsed:Double,fallbackEnd:Double)->Text {
  var result=AttributedString()
  func append(_ value:Substring,opacity:Double=1) {
   guard !value.isEmpty else {return}
   var run=AttributedString(String(value))
   run.foregroundColor=Color.white.opacity(opacity)
   result.append(run)
  }
  func sweep(_ value:Substring,from start:Double,to end:Double) {
   guard !value.isEmpty else {return}
   guard end.isFinite,end>start else {append(value);return}
   let progress=min(1,max(0,(elapsed-start)/(end-start)))*Double(value.count)
   let completed=Int(progress)
   let cursor=value.index(value.startIndex,offsetBy:completed)
   append(value[..<cursor])
   if cursor<value.endIndex {
    let next=value.index(after:cursor)
    let fraction=progress-Double(completed)
    append(value[cursor..<next],opacity:0.45+0.55*fraction)
    append(value[next...],opacity:0.45)
   }
  }
  if line.words.isEmpty {
   sweep(line.text[...],from:line.start,to:line.end.isFinite ? line.end : fallbackEnd)
  } else {
   var cursor=line.text.startIndex
   for word in line.words {
    let value=word.text.trimmingCharacters(in:.whitespacesAndNewlines)
    guard !value.isEmpty,let range=line.text.range(of:value,options:.caseInsensitive,range:cursor..<line.text.endIndex) else {continue}
    append(line.text[cursor..<range.lowerBound])
    sweep(line.text[range],from:word.start,to:word.end)
    cursor=range.upperBound
   }
   append(line.text[cursor...])
  }
  return Text(result)
 }

 private func gapDots(elapsed:Double,size:Double)->some View {
  let diameter=min(10,max(4,size*0.18))
  return HStack(spacing:diameter*1.15) {
   ForEach(0..<3) {dot in
    let wave=(sin(elapsed*7-Double(dot)*0.95)+1)/2
    Circle().frame(width:diameter,height:diameter)
     .opacity(0.35+0.65*wave)
     .scaleEffect(0.80+0.20*wave)
   }
  }.accessibilityHidden(true)
 }

 private func timedLines(elapsed:Double,size:Double,viewport:CGSize)->some View {
  let position=motion.position(at:elapsed,transition:media.provider=="Cider" ? 0.18 : 0.42)
  let focus=position.focus
  let spacing=min(viewport.height*0.35,max(size*2.08,viewport.height*0.31))
  let nearby=max(0,position.row-2)..<min(motion.rows.count,position.row+3)
  return ZStack {
   ForEach(nearby,id:\.self) { index in
    let distance=abs(Double(index)-focus)
    let immediate=index==position.row && media.provider=="Cider"
    let prominence=immediate ? 1 : max(0,1-distance)
    Group {
     switch motion.rows[index].content {
     case .gap:
      gapDots(elapsed:elapsed,size:size)
     case .lyric(let line):
      if index==position.row && !line.words.isEmpty {
       let next=index+1<motion.rows.count ? motion.rows[index+1].start : media.duration
       let label=highlighted(line,elapsed:elapsed,fallbackEnd:next)
       label.hidden().overlay {Rectangle().fill(ink).mask(label)}
        .transaction { transaction in
         transaction.animation=nil
         transaction.disablesAnimations=true
        }
        .accessibilityLabel(Text(line.text))
      } else {
       Text(line.text)
      }
     }
    }
    .fontWeight(.semibold).lineSpacing(size*0.10).lineLimit(2)
    .scaleEffect(0.86+0.14*prominence)
    .opacity(immediate ? 1 : max(0,1-distance*0.53))
    .frame(width:viewport.width*0.94)
    .offset(y:(Double(index)-focus)*spacing)
   }
  }
  .frame(width:viewport.width,height:viewport.height)
  .clipped()
 }
}
