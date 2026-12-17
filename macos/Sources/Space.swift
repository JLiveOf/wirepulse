import AppKit
import simd

private enum NekoArt {
 static let faces:[[Int]] = {
  guard let file=Bundle.main.url(forResource:"neko-rain",withExtension:"json"),
        let data=try? Data(contentsOf:file),
        let paths=try? JSONDecoder().decode([[Int]].self,from:data),
        paths.count==7,paths.allSatisfy({$0.count%4==0}) else {return []}
  return paths
 }()
}

extension WallpaperRenderer {
 private func aurora(dt:Float,pulse:Double,color:SIMD4<Float>){
  if !config.paused {spacePhase += Double(dt)*backgroundMotion.speed*0.016}
  let count=config.renderProfile=="Ligero" ? 64 : 128
  let amplitude=Double(height)*0.1*config.n("bgwave")*(1+pulse*0.45)
  let intensity=config.n("bgcurtain"), phase=spacePhase
  func y(_ t:Double)->Float{
   let a=sin(t*6+phase)+0.42*sin(t*13-phase*0.71)+0.12*sin(t*31+phase)
   return height*0.64+Float(a*amplitude)
  }
  var previous=y(0)
  let stroke=height*0.021
  for i in 1...count {
   let t=Double(i)/Double(count), next=y(t)
   let glow=intensity*(0.74+0.26*sin(t*17+phase))
   for j in 0..<24{
    let lift=Float(j)*stroke*0.74
    var tint=color
    tint.w *= Float(min(1,glow*Double((24-j)*(24-j))/576))
    line(SIMD2(width*Float(i-1)/Float(count),previous-lift),SIMD2(width*Float(t),next-lift),stroke,tint)
   }
   previous=next
  }
 }

 private func wrap(_ value:Double,_ extent:Double)->Double{let v=value.truncatingRemainder(dividingBy:extent);return v<0 ? v+extent:v}
 func drawSpace(time:Float,dt:Float,beat:Double,bpm:Double){guard config.on("bgshow") else{return};let reactive=config.on("bgreact"),target=reactive ? beat:0; backgroundPulse+=(target-backgroundPulse)*(1-exp(-Double(dt)*18));let pulse=backgroundPulse
  backgroundMotion.advance(dt:Double(dt),base:config.n("bgspeed"),direction:config.n("bgdirection"),boost:reactive ? config.n("bgboost"):0,beat:pulse,bpm:bpm,paused:config.paused)
  var color=config.color("bgcolor").rgba;color.w=Float(min(1,config.n("bgopacity")*(1+pulse*0.8)));let thickness=Float(config.n("bgline"))
  let style=config.n("bgstyle")
  if style==3 {aurora(dt:dt,pulse:pulse,color:color);return}
  if style<0.5 || style==2 {
   let count=min(config.renderProfile=="Ligero" ? 80:400,Int(config.n("bgdensity")))
   stars.advance(count:count,dt:Double(dt),speed:backgroundMotion.speed,direction:config.n("bgdirection"),paused:config.paused)
   let size=Float(config.n("bgsize")),spin=config.n("bgspin")
   if style==2 && config.on("bgcollision") && !config.paused && dt>0 {
    stars.separate(count:count,width:Double(width),height:Double(height),scale:6*Double(size)*(1+Double(pulse)*0.5))
   }
   if !config.paused {spacePhase += Double(dt)*spin}
   for i in 0..<count{
    let p=stars.position(i,width:Double(width),height:Double(height))
    let r=StarMotion.stars[i].radius*(1+Float(pulse)*0.5)*size
    let angle=spin==0 ? 0 : spacePhase*(StarMotion.seed(UInt32(i),0x4312)*2-1)
    let c=Float(cos(angle)),s=Float(sin(angle))
    func point(_ x:Float,_ y:Float)->SIMD2<Float>{
     SIMD2(Float(p.x)+(x*c-y*s)*r,Float(p.y)+(x*s+y*c)*r)
    }
    if style==2 {
     guard !NekoArt.faces.isEmpty else {return}
     let face=NekoArt.faces[i%NekoArt.faces.count]
     for j in stride(from:0,to:face.count,by:4){
      line(point(Float(face[j])*0.105,Float(face[j+1])*0.105),
           point(Float(face[j+2])*0.105,Float(face[j+3])*0.105),thickness,color)
     }
    } else {
     for j in 0..<8{
      let a=StarMotion.ring[j],b=StarMotion.ring[j+1]
      line(point(Float(a.x),Float(a.y)),point(Float(b.x),Float(b.y)),thickness,color)
     }
    }
   }
   return
  }
  let spacing=max(config.renderProfile=="Ligero" ? 120:40,config.n("bgspacing")),cols=Int(ceil(Double(width)/spacing))+3,rows=Int(ceil(Double(height)/spacing))+3,startX=floor(-backgroundMotion.x/spacing)-1,startY=floor(-backgroundMotion.y/spacing)-1
  if spaceNodes.count != cols*rows{spaceNodes=[SIMD2<Float>](repeating:.zero,count:cols*rows)}
  for y in 0..<rows{for x in 0..<cols{let gx=startX+Double(x),gy=startY+Double(y),warp=spacing*0.08*pulse;spaceNodes[y*cols+x]=SIMD2(Float(gx*spacing+backgroundMotion.x+sin(gx*0.71+gy*0.93+Double(time)*0.3)*warp),Float(gy*spacing+backgroundMotion.y+cos(gx*0.83-gy*0.63+Double(time)*0.3)*warp))}}
  for y in 0..<(rows-1){for x in 0..<(cols-1){let p=spaceNodes[y*cols+x];line(p,spaceNodes[y*cols+x+1],thickness,color);line(p,spaceNodes[(y+1)*cols+x],thickness,color);line(p,spaceNodes[(y+1)*cols+x+1],thickness,color)}}
 }
}
