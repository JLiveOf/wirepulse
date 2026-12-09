import AppKit
import SwiftUI
import simd

struct GradientPoint: Codable, Equatable { var offset: Double; var color: String }

struct GradientSpec:Codable,Equatable {
 var enabled=false,end="#007aff",angle=0.0
 var stops: [GradientPoint]?
 // Optional for compatibility with layouts created before gradient animation.
 var animated: Bool?
 var linearMotion: Bool?
 var reverse: Bool?
 var speed: Double?
 var isMoving: Bool {enabled && animated == true}
 func angle(at seconds:Double)->Double {
  guard isMoving && linearMotion != true else{return angle}
  return (angle + seconds * min(3,max(0.1,speed ?? 1)) * 30 * (reverse == true ? -1 : 1)).truncatingRemainder(dividingBy:360)
 }
 private var renderTime: Double {floor(ProcessInfo.processInfo.systemUptime * 30)/30}
 var renderAngle: Double {angle(at:renderTime)}
 func offset(at seconds:Double)->Double {
  guard isMoving && linearMotion == true else{return 0}
  return 0.35 * sin(seconds * min(3,max(0.1,speed ?? 1)) * .pi / 3 * (reverse == true ? -1 : 1))
 }
 var renderOffset: Double {offset(at:renderTime)}
 func palette(_ start: String) -> [GradientPoint] {
  guard let stops, stops.count >= 2 else { return [.init(offset:0,color:start),.init(offset:1,color:end)] }
  return stops.sorted { $0.offset < $1.offset }
 }
 func cleaned()->GradientSpec{GradientSpec(enabled:enabled,end:NSColor(hex:end).hex,angle:angle.isFinite ? angle.truncatingRemainder(dividingBy:360):0, stops:stops?.compactMap { point in
  guard point.offset.isFinite else {return nil}; return GradientPoint(offset:min(1,max(0,point.offset)),color:NSColor(hex:point.color).hex)
 },animated:animated,linearMotion:linearMotion,reverse:reverse,speed:speed.flatMap{$0.isFinite ? min(3,max(0.1,$0)):nil})}
 func points(_ w:Double,_ h:Double)->(CGPoint,CGPoint){let a=renderAngle * .pi/180,x=cos(a),y=sin(a),span=abs(x)*w+abs(y)*h;let shift=renderOffset;return(CGPoint(x:w/2+x*span*(shift-0.5),y:h/2+y*span*(shift-0.5)),CGPoint(x:w/2+x*span*(shift+0.5),y:h/2+y*span*(shift+0.5)))}
 func sample(_ start:SIMD4<Float>,_ x:Double,_ y:Double,_ w:Double,_ h:Double)->SIMD4<Float>{
  GradientSampler(self,start,Float(w),Float(h)).color(SIMD2(Float(x),Float(y)),1)
 }

 func shape(_ start:NSColor)->AnyShapeStyle{guard enabled else{return AnyShapeStyle(Color(nsColor:start))};let(a,b)=points(1,1);return AnyShapeStyle(LinearGradient(stops:palette(start.hex).map { Gradient.Stop(color:Color(nsColor:NSColor(hex:$0.color)),location:$0.offset) },startPoint:UnitPoint(x:a.x,y:a.y),endPoint:UnitPoint(x:b.x,y:b.y)))}
}
enum TextMotion {
 static let modes=["none","float","pulse","typewriter","scroll"]
 static func frame(_ mode:String,_ time:Double,_ speed:Double,_ distance:Double,_ count:Int)->(x:Double,y:Double,scale:Double,opacity:Double,characters:Int){let t=max(0,time)*min(5,max(0.1,speed)),wave=sin(t * .pi*2/3);switch mode{case "float":return(0,wave*distance,1,1,count);case "pulse":return(0,0,1+0.05*wave,0.75+0.25*(wave+1)/2,count);case "scroll":return((1-(t/6).truncatingRemainder(dividingBy:1)*2)*distance,0,1,1,count);case "typewriter":return(0,0,1,1,min(count,max(0,Int((t/5).truncatingRemainder(dividingBy:1)*1.5*Double(count)))));default:return(0,0,1,1,count)}}
}

/// Palette parsing and projection happen once per group, outside the vertex loop.
struct GradientSampler {
 let colors:[(offset:Float,color:SIMD4<Float>)]
 let direction:SIMD2<Float>,offset:Float,inverse:Float
 init(_ spec:GradientSpec,_ start:SIMD4<Float>,_ w:Float,_ h:Float){if let stops = spec.stops, stops.count >= 2 {
   colors = stops.sorted { $0.offset < $1.offset }.map { (Float($0.offset),NSColor(hex:$0.color).rgba) }
  } else { colors = [(0,start),(1,NSColor(hex:spec.end).rgba)] }
  let a=spec.renderAngle * Double.pi/180.0;let d=SIMD2<Float>(Float(cos(a)),Float(sin(a)));direction=d;let span:Float=Swift.max(0.0001,abs(d.x)*w+abs(d.y)*h);inverse=1/span;offset=0.5-Float(spec.renderOffset)-simd_dot(SIMD2<Float>(w/2,h/2),d)/span}
 func color(_ point:SIMD2<Float>,_ opacity:Float)->SIMD4<Float>{
  let t = simd_dot(point,direction)*inverse+offset
  var result = colors[0].color
  for i in 1..<colors.count {
   let a = colors[i-1], b = colors[i]
   if t <= a.offset {break}
   if t <= b.offset {
    result = a.color + (b.color-a.color)*((t-a.offset)/(b.offset-a.offset))
    break
   }
   result = b.color
  }
  result.w *= opacity
  return result
 }
}
