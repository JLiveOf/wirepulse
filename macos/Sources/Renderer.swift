import AppKit
import MetalKit
import simd

struct WireVertex { var position:SIMD2<Float>; var uv=SIMD2<Float>(-1,-1); var color:SIMD4<Float> }
struct MeshPoint {var x:Float;var y:Float;var z:Float;var bin:Int;var phase:Float}
final class WallpaperRenderer:NSObject,MTKViewDelegate {
 private static var pipelines=[UInt64:MTLRenderPipelineState]()
 private static let pipelineLock=NSLock()
 var transparent=false
 let config:Configuration;let analyzer:SpectrumAnalyzer;let media:NowPlaying?
 let device:MTLDevice;private let commandQueue:MTLCommandQueue;private let pipeline:MTLRenderPipelineState
 private var smooth=[Float](repeating:0,count:64),peaks=[Float](repeating:0,count:64)
 private var mesh=[MeshPoint](),edges=[(Int,Int)](),density=0
 private var visibility=OrbVisibility(),projected=[SIMD3<Float>]()
 var backgroundPulse=0.0
 var spaceNodes=[SIMD2<Float>]()
 var backgroundMotion=BackgroundMotion()
 let stars=StarMotion()
 var spacePhase=0.0
 private var vertices=[WireVertex](),angle:Float=0,last=ProcessInfo.processInfo.systemUptime
 private var buffers=[MTLBuffer?](repeating:nil,count:3),bufferIndex=0
 private let inFlight=DispatchSemaphore(value:3)
 private var clearedSize: CGSize?
 var frameCount:UInt64=0
 private var sampleTime=ProcessInfo.processInfo.systemUptime,sampleFrames:UInt64=0,lastFrame=0.0,lastFps=0.0
 var fps:Double{ProcessInfo.processInfo.systemUptime-lastFrame>1.5 ? 0:lastFps}
 private var testDisablePatchCulling=false,detail=1.0,drawMs=0.0
 private var adaptTime=0.0
 init(config:Configuration,analyzer:SpectrumAnalyzer,device:MTLDevice,media:NowPlaying?=nil)throws{
  self.config=config;self.analyzer=analyzer;self.device=device;self.media=media
  guard let q=device.makeCommandQueue() else{throw NSError(domain:"WirePulse",code:2,userInfo:[NSLocalizedDescriptionKey:"Metal no pudo crear una cola de dibujo"])};commandQueue=q
  Self.pipelineLock.lock();defer{Self.pipelineLock.unlock()}
  if let cached=Self.pipelines[device.registryID]{pipeline=cached}else{
  let source="""
  #include <metal_stdlib>
  using namespace metal;
  struct V {float2 position;float2 uv;float4 color;};
  struct Out {float4 position [[position]];float2 uv;float4 color;};
  vertex Out wire_vertex(const device V* v [[buffer(0)]],uint i [[vertex_id]]) {Out o;o.position=float4(v[i].position,0,1);o.uv=v[i].uv;o.color=v[i].color;return o;}
  fragment float4 wire_fragment(Out in [[stage_in]],texture2d<float> atlas [[texture(0)]]) {
   float4 tint=in.color;
   if(in.uv.x>=0){
    constexpr sampler filtering(filter::linear,mip_filter::linear);
    tint.a=min(1.0f,tint.a*atlas.sample(filtering,in.uv).r);
   }
   return tint;
  }
  """
  let lib=try device.makeLibrary(source:source,options:nil),descriptor=MTLRenderPipelineDescriptor()
  descriptor.vertexFunction=lib.makeFunction(name:"wire_vertex");descriptor.fragmentFunction=lib.makeFunction(name:"wire_fragment");descriptor.colorAttachments[0].pixelFormat = .bgra8Unorm
  let a=descriptor.colorAttachments[0]!;a.isBlendingEnabled=true;a.sourceRGBBlendFactor = .sourceAlpha;a.destinationRGBBlendFactor = .oneMinusSourceAlpha;a.sourceAlphaBlendFactor = .one;a.destinationAlphaBlendFactor = .oneMinusSourceAlpha
  pipeline=try device.makeRenderPipelineState(descriptor:descriptor);Self.pipelines[device.registryID]=pipeline
  }
  super.init();vertices.reserveCapacity(100000)
 }
 func mtkView(_ view:MTKView,drawableSizeWillChange size:CGSize){}
 func draw(in view:MTKView){
  let light=config.renderProfile=="Ligero"
  let desired=min(light ? 60:1000,config.on("unlimitedfps") ? (view.window?.screen?.maximumFramesPerSecond ?? 60):min(view.window?.screen?.maximumFramesPerSecond ?? 60,Int(config.n("fps"))));if view.preferredFramesPerSecond != desired{view.preferredFramesPerSecond=desired}
  let scale=(view.window?.backingScaleFactor ?? 2)*config.n("quality"),size=CGSize(width:view.bounds.width*scale,height:view.bounds.height*scale)
  if view.drawableSize != size{view.drawableSize=size}
  guard inFlight.wait(timeout:.now()) == .success else{return}
  let now=ProcessInfo.processInfo.systemUptime;let dt=min(0.1,max(0,now-last));last=now
  let started=ProcessInfo.processInfo.systemUptime
  build(width:Float(view.bounds.width),height:Float(view.bounds.height),time:Float(now),dt:Float(dt))
  let elapsed=(ProcessInfo.processInfo.systemUptime-started)*1000;drawMs=drawMs*0.95+elapsed*0.05
  if now-adaptTime>1{adaptTime=now;let budget=1000/Double(max(1,desired));if drawMs>budget*0.65{detail=max(0.5,detail-0.05)}else if drawMs<budget*0.25{detail=min(1,detail+0.025)}}
  // Present one clear frame after decay, then retain it until new geometry arrives.
  // Analysis and peak decay still run every display tick, including the first beat.
  let empty = transparent && vertices.isEmpty
  if empty && clearedSize == size { inFlight.signal(); return }
  guard let descriptor=view.currentRenderPassDescriptor,let drawable=view.currentDrawable else{inFlight.signal();return}
  let bg=config.color("backgroundcolor").rgba
  descriptor.colorAttachments[0].clearColor = !transparent && config.backgroundPath.isEmpty ? MTLClearColor(red:Double(bg.x),green:Double(bg.y),blue:Double(bg.z),alpha:1):MTLClearColorMake(0,0,0,0)
  guard let command=encode(descriptor,reserved:true) else{return};command.present(drawable);command.commit();clearedSize = empty ? size : nil;frameCount+=1;lastFrame=now;if now-sampleTime>=1{lastFps=Double(frameCount-sampleFrames)/(now-sampleTime);sampleTime=now;sampleFrames=frameCount}
 }
 private func encode(_ descriptor:MTLRenderPassDescriptor,reserved:Bool=false)->MTLCommandBuffer?{
  if !reserved && inFlight.wait(timeout:.now()) != .success{return nil};guard let command=commandQueue.makeCommandBuffer(),let encoder=command.makeRenderCommandEncoder(descriptor:descriptor) else{inFlight.signal();return nil}
  let byteCount=vertices.count*MemoryLayout<WireVertex>.stride
  if byteCount>0{
   let slot=bufferIndex;bufferIndex=(bufferIndex+1)%3
   if (buffers[slot]?.length ?? 0)<byteCount{buffers[slot]=device.makeBuffer(length:max(byteCount,1024*1024),options:.storageModeShared)}
   guard let buffer=buffers[slot] else{encoder.endEncoding();inFlight.signal();return nil}
   vertices.withUnsafeBytes{raw in buffer.contents().copyMemory(from:raw.baseAddress!,byteCount:byteCount)}
   encoder.setFragmentTexture(catAtlas ?? blankAtlas,index:0)
   encoder.setRenderPipelineState(pipeline);encoder.setVertexBuffer(buffer,offset:0,index:0);encoder.drawPrimitives(type:.triangle,vertexStart:0,vertexCount:vertices.count)
  }
  encoder.endEncoding();command.addCompletedHandler{[inFlight] _ in inFlight.signal()};return command
 }
 private func makeMesh(_ n:Int){
  density=n;mesh.removeAll(keepingCapacity:true);edges.removeAll(keepingCapacity:true);let m=n*2
  for j in 0...n {for i in 0..<m{
   let lat=Float(j)/Float(n)*Float.pi,lon=Float(i)/Float(m)*Float.pi*2
   mesh.append(MeshPoint(x:sin(lat)*cos(lon),y:cos(lat),z:sin(lat)*sin(lon),bin:min(63,Int((1-abs(cos(lat)))*46+Float(i)/Float(m)*17)),phase:Float(i)*2.399+Float(j)*0.7))
   let a=j*m+i;if j<n{edges.append((a,a+m));edges.append((a,(j+1)*m+(i+1)%m))};edges.append((a,j*m+(i+1)%m))
  }}
  visibility.rebuild(mesh:mesh,edges:edges);projected=Array(repeating:.zero,count:mesh.count)
 }
 private var activeGradient:GradientSampler?
 private func useGradient(_ key:String){guard !key.isEmpty else{activeGradient=nil;return};let spec=config.gradient(key);activeGradient=spec.enabled ? GradientSampler(spec,config.color(key).rgba,width,height):nil}
 var width:Float=1,height:Float=1
 private func point(_ x:Float,_ y:Float)->SIMD2<Float>{SIMD2(x/width*2-1,1-y/height*2)}
 private lazy var blankAtlas=device.makeTexture(descriptor:MTLTextureDescriptor.texture2DDescriptor(pixelFormat:.r8Unorm,width:1,height:1,mipmapped:false))
 private var catAtlas:MTLTexture?
 private func loadCats()->MTLTexture? {
  let boxes=[(1156,790,1110),(1230,732,940),(1074,707,1250),(1110,724,1180),(1267,730,1110),(1030,811,1290),(1231,864,1600)]
  let desc=MTLTextureDescriptor.texture2DDescriptor(pixelFormat:.r8Unorm,width:1024,height:512,mipmapped:true)
  desc.storageMode = .shared
  guard let atlas=device.makeTexture(descriptor:desc) else{return nil}
  for (i,box) in boxes.enumerated(){
   guard let url=Bundle.main.url(forResource:"neko-"+String(i+1),withExtension:"png"),
         let src=CGImageSourceCreateWithURL(url as CFURL,nil),
         let image=CGImageSourceCreateImageAtIndex(src,0,nil),
         let ctx=CGContext(data:nil,width:256,height:256,bitsPerComponent:8,bytesPerRow:1024,space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue) else{return nil}
   ctx.interpolationQuality = .high
   let scale=256.0/CGFloat(box.2)
   ctx.draw(image,in:CGRect(x:128-CGFloat(box.0)*scale,y:128-CGFloat(image.height-box.1)*scale,width:CGFloat(image.width)*scale,height:CGFloat(image.height)*scale))
   let rgba=ctx.data!.assumingMemoryBound(to:UInt8.self)
   let alpha=(0..<65536).map{rgba[4*$0+3]}
   alpha.withUnsafeBytes { bytes in
    atlas.replace(region:MTLRegionMake2D(i%4*256,i/4*256,256,256),mipmapLevel:0,withBytes:bytes.baseAddress!,bytesPerRow:256)
   }
  }
  guard let command=commandQueue.makeCommandBuffer(),let blit=command.makeBlitCommandEncoder() else{return nil}
  blit.generateMipmaps(for:atlas);blit.endEncoding();command.commit()
  return atlas
 }
 func cat(_ index:Int,_ a:SIMD2<Float>,_ b:SIMD2<Float>,_ c:SIMD2<Float>,_ d:SIMD2<Float>,_ color:SIMD4<Float>,_ thickness:Float){
  if catAtlas==nil {catAtlas=loadCats()}
  let u=Float(index%4)/4,v=Float(index/4)/2
  func vertex(_ p:SIMD2<Float>,_ x:Float,_ y:Float)->WireVertex {
   var tint=activeGradient?.color(p,color.w) ?? color
   tint.w *= thickness/0.325
   return WireVertex(position:point(p.x,p.y),uv:SIMD2(x,y),color:tint)
  }
  let tl=vertex(a,u,v),br=vertex(c,u+0.25,v+0.5)
  vertices.append(tl);vertices.append(vertex(b,u+0.25,v));vertices.append(br)
  vertices.append(tl);vertices.append(br);vertices.append(vertex(d,u,v+0.5))
 }
 private func triangle(_ a:SIMD2<Float>,_ b:SIMD2<Float>,_ c:SIMD2<Float>,_ color:SIMD4<Float>){guard let gradient=activeGradient else{vertices.append(WireVertex(position:point(a.x,a.y),color:color));vertices.append(WireVertex(position:point(b.x,b.y),color:color));vertices.append(WireVertex(position:point(c.x,c.y),color:color));return};vertices.append(WireVertex(position:point(a.x,a.y),color:gradient.color(a,color.w)));vertices.append(WireVertex(position:point(b.x,b.y),color:gradient.color(b,color.w)));vertices.append(WireVertex(position:point(c.x,c.y),color:gradient.color(c,color.w)))}
 private func spectrumSegment(_ x:Float,_ y:Float,_ width:Float,_ height:Float,_ color:SIMD4<Float>) {
  let radius=min(1.25,min(width,height)/2)
  guard radius>0 else {return}
  let center=SIMD2(x+width/2,y+height/2)
  let right = x+width-radius, bottom = y+height-radius
  var first = SIMD2<Float>.zero, previous = first
  for (i,unit) in Self.cornerArc.enumerated() {
   let corner = SIMD2(i < 4 || i >= 12 ? right : x+radius, i < 8 ? bottom : y+radius)
   let point = corner + unit*radius
   if i == 0 { first = point } else { triangle(center,previous,point,color) }
   previous = point
  }
  triangle(center,previous,first,color)
 }
 private static let cornerArc: [SIMD2<Float>] = (0..<16).map { i in
  let angle = (Float(i/4)+Float(i%4)/3)*Float.pi/2
  return SIMD2(cos(angle),sin(angle))
 }
 func rect(_ x:Float,_ y:Float,_ w:Float,_ h:Float,_ color:SIMD4<Float>){guard w>0,h>0 else{return};let a=SIMD2(x,y),b=SIMD2(x+w,y),c=SIMD2(x,y+h),d=SIMD2(x+w,y+h);triangle(a,b,c,color);triangle(c,b,d,color)}
 func line(_ a:SIMD2<Float>,_ b:SIMD2<Float>,_ thickness:Float,_ color:SIMD4<Float>){
  if max(a.x,b.x)<0 || min(a.x,b.x)>width || max(a.y,b.y)<0 || min(a.y,b.y)>height{return}
  let delta=b-a,length=simd_length(delta);guard length>0.0001 else{return};let n=SIMD2(-delta.y,delta.x)*(thickness*0.5/length)
  triangle(a-n,b-n,a+n,color);triangle(a+n,b-n,b+n,color)
 }
 private func build(width:Float,height:Float,time:Float,dt:Float){
  self.width=max(1,width);self.height=max(1,height);vertices.removeAll(keepingCapacity:true)
  let snapshot = analyzer.snapshot()
  let bands = snapshot.levels(channel:config.visualAudioChannel)
  let decay=pow(Float(config.n("smoothing")),dt*60)
  // Snapshot published controls once per frame, outside the band and geometry loops.
  let live = snapshot.age < 0.3 && !config.paused
  let gate = Float(config.n("gate")), sensitivity = Float(config.n("sensitivity")), bass = Float(config.n("bass"))
  for i in 0..<64 {
   let input: Float = live ? bands[i] : 0
   let low = snapshot.ranges.indices.contains(i) && snapshot.ranges[i].upperBound > 20 && snapshot.ranges[i].lowerBound < 160
   let v = min(1,max(0,input-gate)*sensitivity*(low ? bass:1))
   smooth[i] = v+(smooth[i]-v)*decay
   if smooth[i]<0.0001 { smooth[i]=0 }
  }
  if !transparent && config.backgroundPath.isEmpty && config.gradient("backgroundcolor").enabled{useGradient("backgroundcolor");var color=config.color("backgroundcolor").rgba;color.w=1;rect(0,0,width,height,color)};useGradient("")
  if !config.backgroundPath.isEmpty{rect(0,0,width,height,SIMD4(0,0,0,Float(config.n("dim")/100)))}
  let followTempo=config.on("bgbpm") && media?.reactToMusic != false
  let beat=config.paused || media?.reactToMusic == false ? 0 : snapshot.motionPulse(useTempo:followTempo)
  if config.on("bgshow") {
   useGradient("bgcolor")
   drawSpace(time:time,dt:dt,beat:beat,bpm:followTempo ? snapshot.gridBpm:0)
  }
  if !config.paused{angle += dt*Float(config.n("rotation"))}
  if config.on("sphere"){
   useGradient("wirecolor")
   let wanted=Int(config.n("density")),n=config.renderProfile=="Ligero" ? min(24,wanted):config.renderProfile=="Automático" ? max(min(12,wanted),Int(Double(wanted)*detail)):wanted;if n != density{makeMesh(n)}
   let bassLevel=snapshot.orbBassLevel(smooth)
   let radius=height*Float(config.n("radius")/100)*(1+bassLevel*Float(config.n("pulse"))),cx=width*Float(config.n("sphereX")/100),cy=height*Float(config.n("sphereY")/100),full=config.on("fullmesh"),deformation=Float(config.n("deformation"))
   let ca=cos(angle),sa=sin(angle),ct=cos(Float(0.23)),st=sin(Float(0.23))
   let optimized = config.on("orboptimized")
   visibility.prepare(bands:smooth,angle:angle,radius:radius,center:SIMD2(cx,cy),deformation:deformation,full:full,width:width,height:height,margin:Float(config.n("glow")+config.n("linewidth")+2),enabled:optimized && !testDisablePatchCulling)
   for i in mesh.indices where visibility.vertex(i){let p=mesh[i];let e=smooth[p.bin],ripple=sin(p.phase+time*1.7)*e,d:Float=1+deformation*(e*(full ? 0.22:0.045)+ripple*(full ? 0.16:0.025));let x=(p.x*ca-p.z*sa)*d,y=p.y*d,z=(p.x*sa+p.z*ca)*d;projected[i]=SIMD3(cx+x*radius,cy+(y*ct-z*st)*radius,z*ct+y*st)}
   let base=config.color("wirecolor").rgba,opacity=Float(config.n("opacity")),thickness=Float(config.n("linewidth")),glow=config.renderProfile=="Ligero" ? 0:Float(config.n("glow")) * (config.renderProfile=="Automático" ? Float(detail*detail):1)
   for pass in (optimized ? 1:0)...1{
    var c=base;c.w=(activeGradient != nil ? 1:base.w)*opacity*(pass==1 ? 0.85:0.24)
    for (index,edge) in edges.enumerated(){if !visibility.edge(index){continue};let (a,b)=edge;var p=projected[a],q=projected[b];if optimized && !OrbVisibility.clipFront(&p,&q){continue};let z=(p.z+q.z)*0.5;if !full && abs(z)>0.25{continue};if (z>0) != (pass==1){continue};let aa=SIMD2(p.x,p.y),bb=SIMD2(q.x,q.y)
     if glow>0{var halo=c;halo.w *= 0.06;line(aa,bb,thickness+glow,halo);halo.w *= 1.5;line(aa,bb,thickness+glow*0.4,halo)}
     line(aa,bb,thickness,c)
    }
   }
   if !full{var c=base;c.w=(activeGradient != nil ? 1:base.w)*opacity*0.48;for j in 0..<14{var previous:SIMD2<Float>?;for i in 0...48{let a=Float(i)/48*Float.pi*2,radial=radius*(0.48+Float(j)*0.007+smooth[i%48]*deformation*0.42),twist=a+sin(a*3+time*0.3+Float(j)*0.13)*0.09,p=SIMD2(cx+cos(twist)*radial,cy+sin(twist)*radial*0.94);if let prev=previous{line(prev,p,thickness,c)};previous=p}}}
  }
  useGradient("")
  if config.on("spectrum"){
   let firstSpectrumVertex = vertices.count
   let segmented = config.on("segmented")
   let minimalColor = config.minimalSpectrumColor.map { NSColor(hex:$0).rgba }
   let flipX = config.spectrumFlipX, flipY = config.spectrumFlipY
   let x=width*Float(config.n("spectrumX")/100),y=height*Float(config.n("spectrumY")/100),h=height*Float(config.n("spectrumHeight")/100),maximum=width*Float(config.n("spectrumWidth")/100),row=h/64,step=max(4,width/240),barHeight=max(1,row*0.68)
   for i in 0..<64{let length=smooth[63-i]*maximum;peaks[i]=max(length,peaks[i]-dt*maximum*0.25)
    if let minimalColor {
     if length > 0 {rect(x,y+Float(i)*row,length,barHeight,minimalColor)}
     continue
    }
    if length>0{var offset:Float=0;while offset<length{let f=offset/max(1,length);let color:SIMD4<Float>;if f<0.4{let t=f/0.4;color=SIMD4(0.34+0.38*t,1-0.14*t,0,1)}else if f<0.75{let t=(f-0.4)/0.35;color=SIMD4(0.72+0.28*t,0.86-0.47*t,0,1)}else{let t=(f-0.75)/0.25;color=SIMD4(1,0.39*(1-t),0.16*t,1)}
     let segmentWidth=min(segmented ? step-1:step,length-offset)
     if segmented{spectrumSegment(x+offset,y+Float(i)*row,segmentWidth,barHeight,color)}
     else {rect(x+offset,y+Float(i)*row,segmentWidth,barHeight,color)}
     offset+=step
    }}
    if peaks[i]>3{rect(x+peaks[i],y+Float(i)*row,1,barHeight,SIMD4(1,0.15,0.2,0.45))}
   }
   if flipX || flipY {
    for index in firstSpectrumVertex..<vertices.count {
     if flipX {vertices[index].position.x *= -1}
     if flipY {vertices[index].position.y *= -1}
    }
   }
  }
 }
 func testOptimizedOrb(){
  config.paused=true;config.values["sphere"]=1;config.values["spectrum"]=0;config.values["bgshow"]=0
  var cases=0
  for detail in [12.0,42.0,72.0]{for full in [0.0,1.0]{for glow in [0.0,15.0]{for center in [(50.0,50.0),(97.0,123.0),(-40.0,120.0),(60.0,-35.0),(300.0,300.0)]{
   config.values["density"]=detail;config.values["fullmesh"]=full;config.values["glow"]=glow;config.values["sphereX"]=center.0;config.values["sphereY"]=center.1;config.values["deformation"]=2
   smooth=(0..<64).map{Float($0%13)/13};angle=Float(cases)*0.371;config.values["orboptimized"]=1;testDisablePatchCulling=true;build(width:320,height:180,time:Float(cases)*1.713,dt:0);let before=vertices
   config.values["orboptimized"]=1;testDisablePatchCulling=false;build(width:320,height:180,time:Float(cases)*1.713,dt:0)
   precondition(before.count==vertices.count,"Optimized orb changed primitive count")
   for i in before.indices{precondition(before[i].position==vertices[i].position && before[i].color==vertices[i].color,"Optimized orb changed geometry or order")};cases+=1
  }}}}
  var a=SIMD3<Float>(0,0,-1),b=SIMD3<Float>(2,0,1);precondition(OrbVisibility.clipFront(&a,&b) && a.z==0 && a.x==1);a=SIMD3(0,0,-2);b=SIMD3(0,0,-1);precondition(!OrbVisibility.clipFront(&a,&b))
  testDisablePatchCulling=false
  print("PASS \(cases) front-clipped Metal orb frames preserve triangles with offscreen culling; silhouette crossings clip at Z=0")
 }
 func testSpectrumFlips() {
  config.paused=true
  config.values["sphere"]=0
  config.values["bgshow"]=0
  config.values["spectrum"]=1
  config.values["spectrumX"]=0
  config.values["spectrumY"]=0
  config.values["spectrumWidth"]=100
  config.values["spectrumHeight"]=100
  smooth=(1...64).map { Float($0)/128 }
  for minimal in [false,true] {
   config.minimalSpectrumColor=minimal ? "#27b2f4" : nil
   config.spectrumFlipX=false;config.spectrumFlipY=false
   build(width:320,height:192,time:0,dt:0)
   let original=vertices
   precondition(!original.isEmpty)
   for (x,y) in [(true,false),(false,true),(true,true)] {
    config.spectrumFlipX=x;config.spectrumFlipY=y
    build(width:320,height:192,time:0,dt:0)
    precondition(vertices.count==original.count)
    for (source,flipped) in zip(original,vertices) {
     let expected=SIMD2(x ? -source.position.x : source.position.x,
                        y ? -source.position.y : source.position.y)
     precondition(flipped.position==expected && flipped.color==source.color)
    }
   }
  }
  print("PASS original and minimalist spectrum vertices remain in their viewport after either flip")
 }
 func renderPreview(to url:URL)throws{
  width=1920;height=1080;build(width:width,height:height,time:1,dt:1/60)
  let td=MTLTextureDescriptor.texture2DDescriptor(pixelFormat:.bgra8Unorm,width:1920,height:1080,mipmapped:false);td.usage=[.renderTarget];td.storageMode = .shared
  guard let texture=device.makeTexture(descriptor:td) else{return};let pass=MTLRenderPassDescriptor();pass.colorAttachments[0].texture=texture;pass.colorAttachments[0].loadAction = .clear;pass.colorAttachments[0].storeAction = .store;let bg=config.color("backgroundcolor").rgba;pass.colorAttachments[0].clearColor=MTLClearColorMake(Double(bg.x),Double(bg.y),Double(bg.z),1)
  guard let command=encode(pass) else{return};command.commit();command.waitUntilCompleted()
  var bytes=[UInt8](repeating:0,count:1920*1080*4);texture.getBytes(&bytes,bytesPerRow:1920*4,from:MTLRegionMake2D(0,0,1920,1080),mipmapLevel:0)
  for i in stride(from:0,to:bytes.count,by:4){bytes.swapAt(i,i+2)}
  let rep=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:1920,pixelsHigh:1080,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:1920*4,bitsPerPixel:32)!
  bytes.withUnsafeBytes{rep.bitmapData!.update(from:$0.baseAddress!.assumingMemoryBound(to:UInt8.self),count:bytes.count)}
  try rep.representation(using:.png,properties:[:])!.write(to:url)
 }
}
