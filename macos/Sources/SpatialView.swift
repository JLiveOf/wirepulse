import AppKit
import WebKit
import ImageIO

@_silgen_name("wp_new") private func makeScene(_ bytes:UnsafeRawPointer?,_ count:Int32)->OpaquePointer?
@_silgen_name("wp_free") private func freeScene(_ scene:OpaquePointer)
@_silgen_name("wp_planet") private func loadPlanet(_ scene:OpaquePointer,_ data:UnsafeRawPointer?,_ count:Int32,_ rgba:UnsafeRawPointer?,_ width:Int32,_ height:Int32)->Int32
@_silgen_name("wp_observer") private func observer(_ scene:OpaquePointer,_ lat:Float,_ lon:Float)
@_silgen_name("wp_draw") private func drawScene(_ scene:OpaquePointer,_ pixels:UnsafeMutableRawPointer?,_ width:Int32,_ height:Int32,_ dt:Float,_ options:UnsafePointer<Float>)

private final class SpatialEngine {
  var scene:OpaquePointer!
  init?(model:Data?) {
    let ptr:OpaquePointer?
    if let model {ptr=model.withUnsafeBytes{makeScene($0.baseAddress,Int32($0.count))}}
    else {ptr=makeScene(nil,0)}
    guard let ptr else{return}
    scene=ptr
    if model==nil {
      for name in ["earth","moon"] {
        guard let mesh=Bundle.main.url(forResource:name,withExtension:"mesh",subdirectory:"Spatial"),
          let data=try? Data(contentsOf:mesh),data.count<10000000,
          let url=Bundle.main.url(forResource:name,withExtension:"png",subdirectory:"Spatial"),
          let source=CGImageSourceCreateWithURL(url as CFURL,nil),
          let image=CGImageSourceCreateImageAtIndex(source,0,nil),
          let ctx=CGContext(data:nil,width:image.width,height:image.height,bitsPerComponent:8,bytesPerRow:image.width*4,space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue|CGBitmapInfo.byteOrder32Big.rawValue) else{return nil}
        ctx.draw(image,in:CGRect(x:0,y:0,width:image.width,height:image.height))
        let ok=data.withUnsafeBytes{loadPlanet(ptr,$0.baseAddress,Int32($0.count),ctx.data,Int32(image.width),Int32(image.height))}
        if ok==0{return nil}
      }
    }
  }
  deinit{if let scene{freeScene(scene)}}
  func render(_ w:Int,_ h:Int,_ dt:Float,_ options:[Float])->CGImage? {
    var data=Data(count:w*h*4)
    data.withUnsafeMutableBytes{drawScene(scene,$0.baseAddress,Int32(w),Int32(h),dt,options)}
    guard let provider=CGDataProvider(data:data as CFData) else{return nil}
    return CGImage(width:w,height:h,bitsPerComponent:8,bitsPerPixel:32,bytesPerRow:w*4,space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:[.byteOrder32Little,CGBitmapInfo(rawValue:CGImageAlphaInfo.premultipliedFirst.rawValue)],provider:provider,decode:nil,shouldInterpolate:true,intent:.defaultIntent)
  }
}

final class SpatialView:NSView {
  var sharing=false
  var item:SceneItem
  var paused=false {didSet{if paused{last=0}}}
  private let audio:SystemAudio,media:NowPlaying
  private var engine:SpatialEngine?
  private var timer:Timer?
  private var busy=false,last=0.0
  private var importer:AvatarImport?
  init(item:SceneItem,audio:SystemAudio,media:NowPlaying){
    self.item=item;self.audio=audio;self.media=media
    super.init(frame:.zero)
    wantsLayer=true
    if item.kind=="avatar" {
      guard LocalAvatar.ready else{return}
      importer=AvatarImport()
      importer?.start{[weak self] data in
        self?.importer=nil
        if let data {self?.load(data)}
      }
    }else{load(nil)}
  }
  required init?(coder:NSCoder){fatalError()}
  deinit{timer?.invalidate()}
  private func load(_ model:Data?){
    DispatchQueue.global(qos:.userInitiated).async{[weak self] in
      let engine=SpatialEngine(model:model)
      DispatchQueue.main.async{[weak self] in
        guard let self,let engine else{return}
        self.engine=engine
        let tick=Timer(timeInterval:1/60,repeats:true){[weak self] _ in self?.tick()}
        self.timer=tick;RunLoop.main.add(tick,forMode:.common)
      }
    }
  }
  private func options()->[Float]{
    func v(_ key:String)->Float{
      switch item.style[key] {
      case .number(let n):return Float(n)
      case .bool(let b):return b ? 1:0
      case .string(let s):if s.first=="#",let rgb=UInt32(s.dropFirst(),radix:16){return Float(rgb&0xffffff)}
      default:break
      }
      return Float(spatialDefaults[key] ?? (key=="gSpace" ? 0x02040b:key=="gTint" ? 0xdfeaff:0))
    }
    let s=audio.analyzer.snapshot()
    var o=[Float](repeating:0,count:36)
    o[0]=s.age<0.5 ? Float(s.bands.max() ?? 0)*(item.kind=="avatar" ? v("aGain"):1):0
    o[1]=Float(media.tempoBpm>0 ? media.tempoBpm:s.bpm)
    o[2]=Float(s.onsetPulse(maximumAge:0.5))
    if item.kind=="avatar"{
      o[13]=media.reactToMusic ? media.danceCue(audioActive:o[0]>0.014):0
      for (i,key) in ["aState","aAmount","aMusic","aYaw","aFov","aLight","aFace","aBlink","aShader"].enumerated(){o[4+i]=v(key)}
      if o[4]==0 && !media.reactToMusic{o[0]=0;if media.watching{o[4]=13}}
    }else{
      o[0]=media.reactToMusic ? Float(s.motionPulse(useTempo:v("gBpm")>0)):0
      for (i,key) in ["gSpace","gSpin","gSpeed","gDuration","gShot","gAuto","gBlend","gX","gY","gSize","gMusic","gCount","gGlow","gHour","gTilt"].enumerated(){o[3+i]=v(key)}
      if v("gReverse")>0{o[4] = -o[4]}
      o[14] *= v("gStars");o[16]=(o[16]-12)*Float.pi/12+0.48;o[17] *= Float.pi/180
      for i in 0..<10{o[18+i]=v("gView"+String(i))}
      for (i,key) in ["gMin","gMax","gMotion","gDepth","gTwinkle","gTint","gLight","gAir"].enumerated(){o[28+i]=v(key)}
    }
    return o
  }
  private func tick(){
    guard let engine,!paused,!busy,window != nil,bounds.width>=1,bounds.height>=1 else{return}
    let avatar=item.kind=="avatar"
    let k=min(avatar ? (window?.backingScaleFactor ?? 1):1.0,(avatar ? 1440.0:1280.0)/max(bounds.width,bounds.height))
    let w=max(1,Int(bounds.width*k)),h=max(1,Int(bounds.height*k))
    let now=CACurrentMediaTime()
    var speed:Float=1
    if avatar{
      if case .number(let n)=item.style["aSpeed"]{speed=Float(n)}
      if item.style["aOn"] == .bool(false) || item.style["aOn"] == .number(0){speed=0}
    }
    let delta=Float(last==0 ? 1/60:now-last)*speed
    last=now;busy=true
    let opts=options()
    let region=sharing ? (Float(999),Float(999)) : GaiaLocation.shared.position
    DispatchQueue.global(qos:.userInitiated).async{[weak self] in
      if !avatar {observer(engine.scene,region.0,region.1)}
      let image=engine.render(w,h,delta,opts)
      DispatchQueue.main.async{[weak self] in
        CATransaction.begin();CATransaction.setDisableActions(true)
        self?.layer?.contents=image;CATransaction.commit()
        self?.busy=false
      }
    }
  }
}

// Only converts private source files to geometry. Never added to the view hierarchy.
private final class AvatarImport:NSObject,WKNavigationDelegate {
  private var web:WKWebView?
  private var completion:((Data?)->Void)?
  func start(_ done:@escaping(Data?)->Void){
    completion=done
    let config=WKWebViewConfiguration()
    config.websiteDataStore = .nonPersistent()
    let page=WKWebView(frame:.zero,configuration:config)
    web=page;page.navigationDelegate=self
    page.loadFileURL(LocalAvatar.page,allowingReadAccessTo:LocalAvatar.root)
    DispatchQueue.main.asyncAfter(deadline:.now()+60){[weak self] in self?.finish(nil)}
  }
  func finish(_ data:Data?){
    web?.stopLoading();web=nil
    let callback=completion;completion=nil;callback?(data)
  }
  func webView(_ page:WKWebView,didFinish navigation:WKNavigation!){
    guard page.url?.path==LocalAvatar.page.path else{return}
    DispatchQueue.global(qos:.userInitiated).async{[weak self] in
      let script=LocalAvatar.script()
      DispatchQueue.main.async{[weak self] in
        guard let self,let web=self.web,let script,web.url?.path==LocalAvatar.page.path else{return}
        web.callAsyncJavaScript("return await "+script,arguments:[:],in:nil,in:.page){[weak self] result in
          guard case .success(let value)=result,let text=value as? String,text.utf8.count<67108864 else{self?.finish(nil);return}
          self?.finish(Data(base64Encoded:text))
        }
      }
    }
  }
}
