import AppKit
import SwiftUI

final class NowPlaying:ObservableObject {
 // One playback clock shared by the desktop and editor.
 @Published var smartReactions = (UserDefaults.standard.object(forKey:"smartReactions") as? Bool) ?? true {didSet{UserDefaults.standard.set(smartReactions,forKey:"smartReactions")}}
 var browserPlayback=false
 var watching:Bool{smartReactions && playing && browserPlayback}
 var reactToMusic:Bool{!smartReactions || (playing && !browserPlayback && ["Spotify","Apple Music","Cider","Music","TIDAL","Deezer","Qobuz","Amazon Music"].contains(provider))}
 private var danceSong: (String,String,String)?
 private var routine=0
 private var lastDanceTick:Double?
 private var remaining=0.0
 func danceCue(audioActive:Bool)->Float {
  guard playing || audioActive else{lastDanceTick=nil;return 0}
  let key=(provider,artist,title)
  let now=ProcessInfo.processInfo.systemUptime
  if let last=lastDanceTick { remaining-=now-last }
  lastDanceTick=now
  if let song=danceSong,song==key,remaining>0 {return Float(routine)}
  let next=Int.random(in:1...(routine==0 ? 3 : 2))
  routine=routine != 0 && next>=routine ? next+1 : next
  danceSong=key
  remaining=Double.random(in:8..<20)
  return Float(routine)
 }
 @Published var provider="Audio del sistema"
 @Published var title=""
 @Published var artist=""
 @Published var album=""
 @Published private(set) var ciderTrackID=""
 @Published var playing=false
 @Published var duration=0.0
 @Published var hasPosition=false
 @Published var position=0.0
 @Published private var songKey=""
 var musicalKey:String{provider=="Cider" && !title.isEmpty && ProcessInfo.processInfo.systemUptime-updated<6 ? songKey : ""}
 @Published var bpm=0.0
 var onTempo:((String,Double,Double,Bool)->Void)?
 private var speed=1.0
 @Published var useCiderBpm=UserDefaults.standard.bool(forKey:"useCiderBpm"){
  didSet{
   UserDefaults.standard.set(useCiderBpm,forKey:"useCiderBpm")
   onTempo?(identity,tempoBpm,updated+6,playing || title.isEmpty)
  }
 }
 var currentCiderSong:Bool{provider=="Cider" && playing && !title.isEmpty && ProcessInfo.processInfo.systemUptime-updated<6}
 var tempoBpm:Double{useCiderBpm ? availableCiderBpm : 0}
 var availableCiderBpm:Double{provider=="Cider" && playing && ProcessInfo.processInfo.systemUptime-updated<6 ? bpm*speed:0}
 @Published var artwork:NSImage?
 @Published var artworkState="Sin portada"
 @Published var note="Selecciona Apple Music o Spotify para mostrar sus metadatos."
 private var updated=ProcessInfo.processInfo.systemUptime,busy=false,artBusy=false
 private struct TempoSample {
  let name,artist,album,id,recording:String
  let duration,bpm,time:Double
  func matches(_ other:TempoSample)->Bool {
   guard !name.isEmpty,name==other.name,artist==other.artist else{return false}
   if !recording.isEmpty && !other.recording.isEmpty{return recording==other.recording}
   if !id.isEmpty && id==other.id{return true}
   return (id.isEmpty || other.id.isEmpty || id.hasPrefix("i.") != other.id.hasPrefix("i.")) &&
    !artist.isEmpty && album==other.album && duration>0 && abs(duration-other.duration)<0.5
  }
 }
 private var tempos=[TempoSample]()
 private var activeSource="",identity="",lastArtAttempt=0.0
 private var artRequest:Task<Void,Never>?
 private var artGeneration:UInt64=0
 private let cache:NSCache<NSString,NSImage> = {
  let images=NSCache<NSString,NSImage>();images.countLimit=32;return images
 }()
 private func cancelArtwork(){
  artGeneration &+= 1;artRequest?.cancel();artRequest=nil;artBusy=false
 }
 static func retainedTempo(_ incoming:Double,previous:Double,sameSong:Bool)->Double{
  if incoming.isFinite && (20...400).contains(incoming){return incoming}
  return sameSong && previous.isFinite && (20...400).contains(previous) ? previous : 0
 }
 static func playbackTime(position:Double,duration:Double,playing:Bool,sampledAt:Double,now:Double,rate:Double=1)->Double {
  let elapsed=max(0,position+(playing ? max(0,now-sampledAt)*rate:0))
  return duration>0 ? min(duration,elapsed):elapsed
 }
 func elapsed()->Double {
  Self.playbackTime(position:position,duration:duration,playing:playing && hasPosition,sampledAt:updated,now:ProcessInfo.processInfo.systemUptime,rate:speed)
 }
 func poll(source:String,ciderURL:String="http://127.0.0.1:10767",ciderToken:String=""){
  guard ["Ninguno","Apple Music","Spotify","Cider","Automático"].contains(source) else{return}
  if activeSource != source {cancelArtwork();lastArtAttempt=0}
  activeSource=source
  guard source != "Ninguno" else{onTempo?("",0,0,true);speed=1;playing=false;position=0;duration=0;updated=ProcessInfo.processInfo.systemUptime;bpm=0;title="";artist="";album="";identity="";ciderTrackID="";provider="Audio del sistema";artwork=nil;artworkState="Sin fuente seleccionada";return}
  guard !busy else{return};busy=true
  let previousID=ciderTrackID
  let hadCider=provider=="Cider" && !title.isEmpty
  DispatchQueue.global(qos:.utility).async{[weak self] in
  let cider = source=="Cider" || source=="Automático" ? CiderReader.read(address:ciderURL,token:ciderToken,previousID:previousID):nil
  let ciderPlaying = cider?["playing"] as? Bool == true
  let outputs = source=="Automático" && !ciderPlaying ? ProviderDetection.activeOutputBundles() : []
  let appleMusicOutput = ProviderDetection.hasAppleMusicOutput(in: outputs)
  let airPlay = ProviderDetection.hasIncomingAirPlayAudio(in:outputs)
  let browser=source=="Automático" && !ciderPlaying && !airPlay ? ProviderDetection.browser(from:outputs):nil
  let script="""
  JSON.stringify((function(){
   function read(fn,f){try{return fn();}catch(e){return f;}}
   function player(kind){try{var a=Application(kind=='Spotify'?'\(ProviderDetection.spotifyBundleID)':'\(ProviderDetection.appleMusicBundleID)');if(!a.running())return null;var t=a.currentTrack(),title=read(function(){return t.name();},'');if(!title)return null;return {provider:kind,kind:'player',title:title,artist:read(function(){return t.artist();},''),album:read(function(){return t.album();},''),id:read(function(){return kind=='Spotify'?t.id():t.persistentID();},''),duration:read(function(){return t.duration()/(kind=='Spotify'?1000:1);},0),position:read(function(){return a.playerPosition();},null),playing:read(function(){return a.playerState()=='playing';},false),art:kind=='Spotify'?read(function(){return t.artworkUrl();},''):''};}catch(e){return null;}}
   function browser(){\(browser?.script ?? "return null;")}
   if('\(source)'!='Automático')return player('\(source)')||{};
   var candidates=[player('Apple Music'),player('Spotify')].filter(function(p){return p!=null;}),playing=candidates.filter(function(p){return p.playing;});
   if(playing.length)return playing[0];var web=browser();if(web)return web;return candidates[0]||{};
  })())
  """
   let useBrowserFallback = browser?.scriptable == false && !appleMusicOutput
   let (data,error) = source == "Cider" || ciderPlaying || useBrowserFallback
    ? (Optional<Data>.none, "") : Self.run(arguments: ["-l","JavaScript","-e",script])
   let sampleTime=ProcessInfo.processInfo.systemUptime
   var info = data.flatMap { try? JSONSerialization.jsonObject(with: $0) as? [String:Any] }
   let hasPlayingMetadata = info?["kind"] as? String == "player" && info?["playing"] as? Bool == true
   if appleMusicOutput && !hasPlayingMetadata {
    if info?["provider"] as? String != "Apple Music" {
     info = ["provider": "Apple Music", "kind": "player"]
    }
    info?["playing"] = true
   } else if useBrowserFallback {
    info = browser?.fallback
   }
   if airPlay && (info?["kind"] as? String != "player" || info?["playing"] as? Bool != true) {
    info=["provider":"AirPlay","kind":"airplay","title":L10n.text("Audio de AirPlay"),"playing":true]
   }
   if let cider {
    let otherNativePlaying = info?["kind"] as? String == "player" && info?["playing"] as? Bool == true
    if source=="Cider" || cider["playing"] as? Bool==true ||
       (hadCider && !otherNativePlaying && !airPlay) || (!otherNativePlaying && !airPlay && info?["title"] as? String == nil) {info=cider}
   }
   let result=info
   DispatchQueue.main.async{guard let self=self else{return};self.busy=false;guard self.activeSource==source else{return}
    defer{self.onTempo?(self.identity,self.tempoBpm,self.updated+6,self.playing || self.title.isEmpty)}
    guard let info=result,(error.isEmpty || ["Cider","AirPlay"].contains(result?["provider"] as? String ?? "") || appleMusicOutput) else{self.note="Autoriza WirePulse en Privacidad y seguridad → Automatización para leer \(source).";return}
    if info["provider"] as? String=="Cider",info["title"]==nil,
       self.provider=="Cider",!self.title.isEmpty {
     self.position=(info["position"] as? Double).flatMap{$0.isFinite && $0>=0 ? $0 : nil} ?? self.elapsed()
     self.playing=false;self.songKey=""
     self.updated=ProcessInfo.processInfo.systemUptime
     return
    }
    let next=info["title"] as? String ?? "",artist=info["artist"] as? String ?? "",album=info["album"] as? String ?? "",pid=info["id"] as? String ?? ""
    let resolved=info["provider"] as? String ?? "Audio del sistema",isBrowser=info["kind"] as? String=="browser",spotify=resolved=="Spotify" && !isBrowser
    let ciderTrackID=info["ciderTrackID"] as? String ?? ""
    let duration=info["duration"] as? Double ?? 0
    let raw=info["bpm"] as? Double ?? 0
    let sampleTempo=TempoSample(name:next,artist:artist,album:album,id:ciderTrackID,recording:info["recording"] as? String ?? "",duration:duration,bpm:raw,time:sampleTime)
    self.tempos.removeAll{sampleTime-$0.time>=15}
    let prior=self.tempos.first{$0.matches(sampleTempo)}
    if resolved=="Cider" && ((20...400).contains(raw) || prior != nil) {
     self.tempos.removeAll{$0.matches(sampleTempo)}
     self.tempos.insert(TempoSample(name:next,artist:artist,album:album,id:ciderTrackID,recording:sampleTempo.recording.isEmpty ? (prior?.recording ?? "") : sampleTempo.recording,duration:duration,bpm:Self.retainedTempo(raw,previous:prior?.bpm ?? 0,sameSong:prior != nil),time:sampleTime),at:0)
     if self.tempos.count>2 {self.tempos.removeLast()}
    }
    if self.ciderTrackID != ciderTrackID {self.ciderTrackID=ciderTrackID}
    let factor=info["rate"] as? Double ?? 1
    self.speed=(0.1...4).contains(factor) ? factor:1
    self.songKey=resolved=="Cider" ? (info["key"] as? String ?? "") : ""
    self.browserPlayback=isBrowser;self.provider=resolved;self.bpm=resolved=="Cider" ? Self.retainedTempo(info["bpm"] as? Double ?? 0,previous:prior?.bpm ?? 0,sameSong:prior != nil):0
    let stableID=resolved=="Cider" && !sampleTempo.recording.isEmpty ? sampleTempo.recording : pid
    let key=resolved+"|"+stableID+"|"+next+"|"+artist+"|"+album,changed=key != self.identity
    let sample=info["position"] as? Double
    self.hasPosition=info["hasPosition"] as? Bool ?? (sample.map{$0.isFinite && $0>=0} ?? false)
    self.title=next;self.artist=artist;self.album=album;self.duration=info["duration"] as? Double ?? 0;self.position=self.hasPosition ? (sample ?? 0) : 0;self.playing=info["playing"] as? Bool ?? false;self.updated=info["positionSampledAt"] as? Double ?? sampleTime;self.note=next.isEmpty ? "\(source) no tiene una canción activa.":"Leyendo \(resolved)"
    if changed{self.cancelArtwork();self.identity=key;self.artwork=self.cache.object(forKey:key as NSString);self.lastArtAttempt=0;self.artworkState=self.artwork==nil ? "Esperando portada":"Portada en caché"}
    if isBrowser{self.artworkState="Sin portada proporcionada por esta aplicación"}
    if resolved=="AirPlay"{self.artworkState="Sin portada"}
    guard resolved != "AirPlay",!isBrowser,!next.isEmpty,self.artwork==nil,!self.artBusy,ProcessInfo.processInfo.systemUptime-self.lastArtAttempt>=6 else{return}
    let generation=self.artGeneration
    self.artBusy=true;self.lastArtAttempt=ProcessInfo.processInfo.systemUptime;self.artworkState="Leyendo portada de \(resolved)…"
    if (spotify || resolved=="Cider"),let address=info["art"] as? String,let url=URL(string:address),url.scheme=="https"{
     self.artRequest=Task{[weak self] in
      let bytes=try? await ArtworkDownload.read(url)
      guard !Task.isCancelled else{return}
      let image=bytes.flatMap{NSImage(data:$0)}
      await MainActor.run{[weak self] in self?.finishArtwork(image,key:key,generation:generation,message:"Spotify aún no devuelve una portada válida")}
     }
    }else if !spotify && resolved != "Cider"{
     guard let executable=currentExecutableURL() else{self.artBusy=false;self.artworkState="No se encuentra el lector de portadas. Cierra y vuelve a abrir WirePulse.";return}
     DispatchQueue.global(qos:.utility).async{[weak self] in let (bytes,error)=Self.run(arguments:["--music-artwork",pid],executable:executable);let image=bytes.flatMap{NSImage(data:$0)};DispatchQueue.main.async{self?.finishArtwork(image,key:key,generation:generation,message:error.isEmpty ? "Apple Music aún no ha cargado la portada":error)}}
    }else{self.artBusy=false;self.artworkState="Spotify no ha proporcionado una URL de portada"}
   }
  }
 }
 private func finishArtwork(_ image:NSImage?,key:String,generation:UInt64,message:String){
  guard identity==key,artGeneration==generation else{return}
  artBusy=false;artRequest=nil
  if let image=image,image.isValid{artwork=image;cache.setObject(image,forKey:key as NSString);artworkState="Portada cargada"}else{artworkState=message}
 }
 private static func run(arguments:[String],executable:URL=URL(fileURLWithPath:"/usr/bin/osascript"))->(Data?,String){
  let p=Process();p.executableURL=executable;p.arguments=arguments;let output=Pipe(),error=Pipe();p.standardOutput=output;p.standardError=error
  do{try p.run();let bytes=output.fileHandleForReading.readDataToEndOfFile();p.waitUntilExit();let message=error.fileHandleForReading.readDataToEndOfFile();return p.terminationStatus==0 ? (bytes,""):(nil,String(data:message,encoding:.utf8) ?? "Error de automatización")}
  catch{return(nil,error.localizedDescription)}
 }
}

struct ProviderBadge:View{
 @ObservedObject var media:NowPlaying
 let audio:SystemAudio
 let size:CGFloat
 private func tempo()->String{
  if !media.playing && !media.title.isEmpty{return ""}
  let exact=media.availableCiderBpm
  if exact>0{return String(format:"%.0f BPM",exact)}
  let frame=audio.analyzer.snapshot()
  guard frame.age<0.5,frame.beatConfidence>=0.45,frame.bpm>0,audio.analyzer.analysis.rms>0 else{return ""}
  return String(format:"≈%.0f BPM",frame.bpm)
 }
 var body:some View{
  VStack(spacing:2){
   Text(media.provider=="Audio del sistema" ? L10n.text(media.provider):media.provider)
    .padding(6).background(.white.opacity(0.12),in:RoundedRectangle(cornerRadius:6))
   TimelineView(.periodic(from:.now,by:0.5)){_ in
    let label=tempo()
    if !label.isEmpty{Text(label).monospacedDigit().foregroundStyle(.white.opacity(0.85))}
   }
  }.font(.system(size:size)).lineLimit(1).minimumScaleFactor(0.75)
 }
}

struct MusicCard:View {
 @ObservedObject var config:Configuration;@ObservedObject var media:NowPlaying;@ObservedObject var audio:SystemAudio
 private func stamp(_ t:Double)->String{let s=max(0,Int(t));return String(format:"%d:%02d",s/60,s%60)}
 var body:some View{
  GeometryReader{g in
   if config.on("card") && (!config.on("hideidle") || !media.title.isEmpty){
    let h=g.size.height,cover=max(56,h*0.10),width=min(850,max(260,g.size.width*0.44))
    VStack(spacing:h*0.015){
     HStack(spacing:g.size.width*0.013){
      Group{if let image=media.artwork{Image(nsImage:image).resizable().aspectRatio(contentMode:.fill)}else{Image(systemName:"music.note").font(.system(size:cover*0.45)).frame(maxWidth:.infinity,maxHeight:.infinity).background(Color.white.opacity(0.12))}}
       .frame(width:cover,height:cover).clipped().clipShape(RoundedRectangle(cornerRadius:h*0.02))
      VStack(alignment:.leading,spacing:5){
       Text(media.title.isEmpty ? "Audio del sistema":media.title).font(.system(size:max(15,h*0.027),weight:.bold)).lineLimit(1)
       Text(media.title.isEmpty ? "WirePulse para macOS":media.artist).font(.system(size:max(12,h*0.0225))).foregroundStyle(.white.opacity(0.8)).lineLimit(1)
       Text(media.title.isEmpty ? (audio.running ? "Orbe y LED reactivos al audio real":audio.status):media.album).font(.system(size:max(10,h*0.019))).foregroundStyle(.white.opacity(0.6)).lineLimit(1)
      }.frame(maxWidth:.infinity,alignment:.leading)
      ProviderBadge(media:media,audio:audio,size:max(9,h*0.016))
     }
     if media.provider != "AirPlay" { DisplayFrames(active:!config.paused && (media.playing || config.gradient("accent").isMoving)){ frame in
      let ink=config.gradient("accent").shape(config.color("accent"),at:frame)
      VStack(spacing:7){
      GeometryReader{p in ZStack(alignment:.leading){Capsule().fill(.white.opacity(0.18));Capsule().fill(ink).frame(width:p.size.width*(media.duration>0 ? media.elapsed()/media.duration:0))}}.frame(height:max(3,h*0.0065))
      HStack{Text(stamp(media.elapsed()));Spacer();Text(media.duration>0 ? "−"+stamp(media.duration-media.elapsed()):"—")}.font(.system(size:max(10,h*0.019))).foregroundStyle(.white.opacity(0.6))
     }}}
    }.padding(.horizontal,max(16,g.size.width*0.015)).padding(.vertical,h*0.02).frame(width:width)
     .background(.ultraThinMaterial,in:RoundedRectangle(cornerRadius:h*0.033))
     .overlay(RoundedRectangle(cornerRadius:h*0.033).stroke(.white.opacity(0.25),lineWidth:1))
     .foregroundStyle(.white).environment(\.colorScheme,.dark)
     .scaleEffect(config.n("cardscale"),anchor:config.topCentered ? .topLeading:.bottomLeading)
     .frame(maxWidth:.infinity,maxHeight:.infinity,alignment:config.topCentered ? .topLeading:.bottomLeading)
     .padding(.leading,config.topCentered ? (g.size.width-width*config.n("cardscale"))/2:g.size.width*config.n("cardX")/100)
     .padding(.top,config.topCentered ? h*config.topMargin/100:0)
     .padding(.bottom,config.topCentered ? 0:h*config.n("cardY")/100)
   }
  }.allowsHitTesting(false)
 }
}


private final class ArtworkDownload:NSObject,URLSessionTaskDelegate {
 static func read(_ url:URL) async throws -> Data {
  let limit=20*1024*1024
  guard url.scheme=="https" else{throw URLError(.unsupportedURL)}
  let config=URLSessionConfiguration.ephemeral
  config.timeoutIntervalForResource=8
  let session=URLSession(configuration:config)
  defer{session.invalidateAndCancel()}
  let (bytes,response)=try await session.bytes(from:url,delegate:ArtworkDownload())
  guard let http=response as? HTTPURLResponse,http.statusCode==200,response.expectedContentLength<=Int64(limit) else{
   throw URLError(.badServerResponse)
  }
  var image=Data()
  for try await byte in bytes{
   guard image.count<limit else{throw URLError(.dataLengthExceedsMaximum)}
   image.append(byte)
  }
  return image
 }
 func urlSession(_ session:URLSession,task:URLSessionTask,willPerformHTTPRedirection response:HTTPURLResponse,newRequest request:URLRequest,completionHandler:@escaping(URLRequest?)->Void){completionHandler(nil)}
}
