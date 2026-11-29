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
  return text.split(whereSeparator: \.isNewline).flatMap { row -> [LyricLine] in
   let row = String(row), source = row as NSString
   let matches = pattern.matches(in:row,range:NSRange(location:0,length:source.length))
   guard let last = matches.last else {return []}
   let body = source.substring(from:NSMaxRange(last.range)).trimmingCharacters(in:.whitespaces)
   guard !body.isEmpty else {return []}
   return matches.compactMap { match in
    guard let minutes=Double(source.substring(with:match.range(at:1))),
          let seconds=Double(source.substring(with:match.range(at:2)).replacingOccurrences(of:":",with:".")),
          minutes.isFinite,seconds.isFinite else {return nil}
    return LyricLine(start:minutes*60+seconds,end:.infinity,text:body,words:[])
   }
  }.sorted { $0.start < $1.start }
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

struct SceneLyricsView: View {
 @ObservedObject var media:NowPlaying
 @ObservedObject var config:Configuration
 let item:SceneItem
 @AppStorage("lrclibAppID") private var appID=""
 @State private var lyrics=SongLyrics()
 static let tokenInstructions="En Cider, abre Connectivity, activa la API local y crea un token con permisos Playback y Lyrics. Pégalo en WirePulse → Conexiones de terceros."

 var body:some View {
  GeometryReader { geometry in
   TimelineView(.animation) { context in
    let size=item.textSize>0 ? item.textSize : max(8,geometry.size.height*0.22)
    let elapsed=media.elapsed()
    Group {
     if lyrics.needsToken {
      Text(L10n.text(Self.tokenInstructions))
     } else if lyrics.instrumental || lyrics.lines.isEmpty {
      if !item.hideMissingLyrics {Text(L10n.text(lyrics.instrumental ? "Canción instrumental" : "Letra no encontrada"))}
     } else if !lyrics.timed {
      ScrollView {Text(lyrics.lines.map(\.text).joined(separator:"\n")).frame(maxWidth:.infinity)}
     } else {
      timedLines(elapsed:elapsed,date:context.date)
     }
    }
    .font(.system(size:size)).minimumScaleFactor(0.25).multilineTextAlignment(.center)
    .foregroundStyle(Color(nsColor:NSColor(hex:item.color)))
    .frame(maxWidth:.infinity,maxHeight:.infinity).clipped()
   }
  }.task(id:[media.provider,media.title,media.artist,media.album,config.ciderURL,config.ciderToken,appID]) {
   lyrics=SongLyrics()
   let value=await LyricsService.shared.load(provider:media.provider,title:media.title,artist:media.artist,
    album:media.album,duration:media.duration,ciderURL:config.ciderURL,token:config.ciderToken,appID:appID)
   if !Task.isCancelled {lyrics=value}
  }
 }

 private func highlighted(_ line:LyricLine,elapsed:Double)->Text {
  var cursor=line.text.startIndex
  var result=Text("")
  for word in line.words {
   let value=word.text.trimmingCharacters(in:.whitespacesAndNewlines)
   guard !value.isEmpty,let range=line.text.range(of:value,options:.caseInsensitive,range:cursor..<line.text.endIndex) else {continue}
   result=result+Text(String(line.text[cursor..<range.lowerBound]))
   let phase=min(1,max(0,(elapsed-word.start)/(word.end-word.start)))
   let written=line.text[range]
   let split=written.index(written.startIndex,offsetBy:Int(Double(written.count)*phase))
   result=result+Text(String(written[..<split])).foregroundColor(.white)
   result=result+Text(String(written[split...])).foregroundColor(.white.opacity(0.5))
   cursor=range.upperBound
  }
  return result+Text(String(line.text[cursor...]))
 }

 private func timedLines(elapsed:Double,date:Date)->some View {
  let lines=lyrics.lines
  let index=lines.lastIndex { $0.start<=elapsed } ?? -1
  let active=index>=0 ? lines[index] : nil
  let next=index+1<lines.count ? lines[index+1] : nil
  let gap=active == nil || (elapsed >= (active?.end ?? .infinity) && (next?.start ?? media.duration)-(active?.end ?? .infinity)>=0.45)
  let before=gap ? active?.text ?? "" : index>0 ? lines[index-1].text : ""
  return VStack(spacing:2) {
   Text(before).opacity(0.55).lineLimit(1)
   if gap {
    HStack(spacing:5) {
     ForEach(0..<3) {dot in Circle().frame(width:5,height:5)
       .opacity(media.playing ? 0.35+0.65*(sin(date.timeIntervalSinceReferenceDate*8-Double(dot))+1)/2 : 0.5) }
    }
   } else if let active {
    if active.words.isEmpty {Text(active.text).bold().lineLimit(2)}
    else {
     highlighted(active,elapsed:elapsed).bold().lineLimit(2)
    }
   }
   Text(next?.text ?? "").opacity(0.55).lineLimit(1)
  }.animation(.easeOut(duration:0.23),value:index)
 }
}
