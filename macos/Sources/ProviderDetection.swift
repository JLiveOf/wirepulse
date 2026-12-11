import AppKit
import CoreAudio

struct BrowserAudioSource {
 let name:String
 let bundleID:String
 let scriptable:Bool
 var fallback:[String:Any]{["provider":name,"kind":"browser","title":"Audio de \(name)","playing":true]}
 var script:String {
  guard scriptable else{return "return null;"}
  let tab=bundleID=="com.apple.Safari" ? "a.windows()[0].currentTab()":"a.windows()[0].activeTab()"
  let title=bundleID=="com.apple.Safari" ? "t.name()":"t.title()"
  return """
  try{var a=Application('\(bundleID)'),t=\(tab),u=t.url(),title=\(title),host=(u.match(/^https?:\\/\\/([^\\/?#]+)/i)||[])[1]||'';host=host.toLowerCase();var provider='\(name)';
  if(host=='music.youtube.com')provider='YouTube Music';else if(host=='youtube.com'||host.endsWith('.youtube.com')||host=='youtu.be')provider='YouTube';else if(host=='music.apple.com')provider='Apple Music';else if(host=='open.spotify.com')provider='Spotify';else if(host=='soundcloud.com'||host.endsWith('.soundcloud.com'))provider='SoundCloud';else if(host=='listen.tidal.com')provider='TIDAL';else if(host=='www.deezer.com'||host=='deezer.com')provider='Deezer';
  return {provider:provider,kind:'browser',title:title,artist:'\(name)',album:'Pestaña activa',playing:true,duration:0,position:0,id:host};
  }catch(e){return {provider:'\(name)',kind:'browser',title:'Audio de \(name)',artist:'',album:'',playing:true,duration:0,position:0,id:''};}
  """
 }
}
enum ProviderDetection {
 static let appleMusicBundleID = "com.apple.Music"
 static let spotifyBundleID = "com.spotify.client"
 private static let ciderBundleIDs = ["sh.cider.electron", "sh.cider", "com.cidercollective.cider"]
 private static let nativePlayerBundleIDs = ciderBundleIDs + [appleMusicBundleID, spotifyBundleID]

 static func hasAppleMusicOutput(in bundles: [String]) -> Bool {
  bundles.contains { matchesBundle($0, appleMusicBundleID) }
 }

 private static func matchesBundle(_ bundle: String, _ prefix: String) -> Bool {
  let bundle = bundle.lowercased(), prefix = prefix.lowercased()
  return bundle == prefix || bundle.hasPrefix(prefix + ".")
 }
 static func hasIncomingAirPlayAudio(in bundles: [String]) -> Bool {
  guard bundles.contains("com.apple.controlcenter") else { return false }

  // Control Center also plays system sounds. Require an established receiver connection.
  let probe = Process()
  probe.executableURL = URL(fileURLWithPath: "/usr/sbin/lsof")
  probe.arguments = ["-nP", "-a", "-c", "ControlCe", "-iTCP:5000,7000", "-sTCP:ESTABLISHED", "-Fn"]
  let output = Pipe()
  probe.standardOutput = output
  probe.standardError = FileHandle.nullDevice
  guard (try? probe.run()) != nil else { return false }
  let data = output.fileHandleForReading.readDataToEndOfFile()
  probe.waitUntilExit()
  return String(decoding: data, as: UTF8.self).split(separator: "\n").contains { line in
   guard line.hasPrefix("n"), let local = line.components(separatedBy: "->").dropLast().last else { return false }
   return local.hasSuffix(":7000") || local.hasSuffix(":5000")
  }
 }
 static func activeOutputBundles()->[String]{activeOutputs().map(\.bundle)}
 static func activeOutputs()->[(id:AudioObjectID,bundle:String)]{
  var address=AudioObjectPropertyAddress(mSelector:kAudioHardwarePropertyProcessObjectList,mScope:kAudioObjectPropertyScopeGlobal,mElement:kAudioObjectPropertyElementMain),size:UInt32=0
  guard AudioObjectGetPropertyDataSize(AudioObjectID(kAudioObjectSystemObject),&address,0,nil,&size)==noErr else{return []}
  guard size>0 else{return []}
  var ids=[AudioObjectID](repeating:0,count:Int(size)/MemoryLayout<AudioObjectID>.size)
  let result=ids.withUnsafeMutableBytes{AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject),&address,0,nil,&size,$0.baseAddress!)}
  guard result==noErr else{return []};var bundles=[(id:AudioObjectID,bundle:String)]()
  for object in ids{
   var active:UInt32=0,n=UInt32(MemoryLayout<UInt32>.size);var property=AudioObjectPropertyAddress(mSelector:kAudioProcessPropertyIsRunningOutput,mScope:kAudioObjectPropertyScopeGlobal,mElement:kAudioObjectPropertyElementMain)
   guard AudioObjectGetPropertyData(object,&property,0,nil,&n,&active)==noErr,active != 0 else{continue}
   property.mSelector=kAudioProcessPropertyBundleID;var value:UnsafeRawPointer?;n=UInt32(MemoryLayout<UnsafeRawPointer?>.size)
   if AudioObjectGetPropertyData(object,&property,0,nil,&n,&value)==noErr,let value=value{bundles.append((object,Unmanaged<CFString>.fromOpaque(value).takeRetainedValue() as String))}
  };return bundles
 }
 static func musicOutput(preferred:String)->[AudioObjectID]{
  let players = nativePlayerBundleIDs
  let browsers = ["com.apple.Safari","com.google.Chrome","com.microsoft.edgemac","com.brave.Browser",
                  "org.mozilla.firefox","company.thebrowser.Browser","com.apple.WebKit.WebContent"]
  let outputs = activeOutputs()
  let prefixes: [String]
  switch preferred {
  case "Apple Music": prefixes = [appleMusicBundleID]
  case "Spotify": prefixes = [spotifyBundleID]
  case "Cider": prefixes = ciderBundleIDs
  default: prefixes = []
  }
  func matching(_ prefix:String)->[AudioObjectID] {
   outputs.filter { matchesBundle($0.bundle, prefix) }.map(\.id).sorted()
  }
  for prefix in prefixes + players + browsers {
   let matches = matching(prefix)
   if !matches.isEmpty { return matches }
  }
  return []
 }
 static func browser(from bundles:[String])->BrowserAudioSource?{
  let definitions:[(String,String,Bool)]=[("Safari","com.apple.Safari",true),("Google Chrome","com.google.Chrome",true),("Microsoft Edge","com.microsoft.edgemac",true),("Brave","com.brave.Browser",true),("Firefox","org.mozilla.firefox",false),("Arc","company.thebrowser.Browser",false),("Navegador WebKit","com.apple.WebKit.WebContent",false)]
  let front=NSWorkspace.shared.frontmostApplication?.bundleIdentifier
  let candidates=definitions.filter{d in bundles.contains{$0==d.1 || $0.hasPrefix(d.1+".")}}
  guard let match=candidates.first(where:{$0.1==front}) ?? candidates.first else{
   let apps=NSWorkspace.shared.runningApplications.filter{app in guard app.activationPolicy == .regular,let id=app.bundleIdentifier else{return false};return !nativePlayerBundleIDs.contains { matchesBundle(id, $0) } && bundles.contains { matchesBundle($0, id) }}
   guard let app=apps.first(where:{$0.bundleIdentifier==front}) ?? apps.first,let id=app.bundleIdentifier else{return nil}
   return BrowserAudioSource(name:app.localizedName ?? "Audio del sistema",bundleID:id,scriptable:false)
  }
  return BrowserAudioSource(name:match.0,bundleID:match.1,scriptable:match.2)
 }
}
