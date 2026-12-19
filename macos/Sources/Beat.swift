import Foundation

struct BeatFrame {var pulse=0.0,bpm=0.0,confidence=0.0;var count:Int64=0}
final class BeatTracker {
 private let bassPeriod=BassPeriod()
 private var previous=[Double](repeating:0,count:64),history=[Double](repeating:0,count:480),intervals=[Double](repeating:0,count:12)
 private var cursor=0,samples=0,intervalCount=0,intervalCursor=0,estimateAt=0
 private var time=0.0,lastBeat = -100.0,mean=0.001,pulse=0.0,bpm=0.0,confidence=0.0,quiet=0.0,previousEnergy=0.0
 private var beats:Int64=0
 func feed(bands:[Float],ranges:[ClosedRange<Double>],energy:Double,dt:Double,estimateBpm:Bool=true,bassOnly:Bool=false,bassLevel:Double=0)->BeatFrame{
  time+=dt;pulse*=exp(-dt*7);var novelty=0.0,weight=0.0
  for i in 0..<64{if bassOnly && ranges[i].upperBound>160 {break};let w=ranges.indices.contains(i) && ranges[i].upperBound<=250 ? 2.0:1.0;novelty+=max(0,Double(bands[i])-previous[i])*w;weight+=w;previous[i]=Double(bands[i])}
  novelty/=max(1,weight);novelty=max(novelty,max(0,energy-previousEnergy)*0.25);previousEnergy=energy
  if energy<0.0001{quiet+=dt;novelty=0}else{quiet=0}
  let threshold=max(0.002,mean*1.8)
  if quiet==0 && novelty>threshold && time-lastBeat>0.18{let interval=time-lastBeat;if estimateBpm && interval>0.23 && interval<1.6{intervals[intervalCursor%12]=interval;intervalCursor+=1;intervalCount=min(intervalCount+1,12)};lastBeat=time;beats+=1;pulse=min(1,max(0.3,novelty/max(0.008,threshold*2)))}
  mean+=min(1,dt/1.5)*(novelty-mean)
  if estimateBpm {history[cursor]=novelty;cursor=(cursor+1)%480;samples=min(480,samples+1);estimateAt+=1
  if estimateAt>=30{estimateAt=0;estimate(dt:dt)}}
  if !estimateBpm || quiet>2 {
   cursor=0;samples=0;intervalCount=0;intervalCursor=0;estimateAt=0;bpm=0;confidence=0
  }
  if quiet>2{pulse=0}
  let classic=BeatFrame(pulse:pulse,bpm:bpm,confidence:confidence,count:beats)
  return bassPeriod.apply(classic,bassLevel,novelty,dt,estimateBpm && quiet<0.4)
 }
 private func estimate(dt:Double){guard samples>=180,intervalCount>=2 else{return};let sorted=Array(intervals.prefix(intervalCount)).sorted();var prior=60/sorted[sorted.count/2];while prior<40{prior*=2};while prior>240{prior/=2}
  var best=0.0,bestLag=0;let minimum=max(2,Int(floor(60/(240*dt)))),maximum=min(samples/2,Int(ceil(60/(40*dt))))
  guard minimum<=maximum else{return}
  for lag in minimum...maximum{var dot=0.0,a=0.0,b=0.0;for i in lag..<samples{let x=history[(cursor-1-i+960)%480],y=history[(cursor-1-i+lag+960)%480];dot+=x*y;a+=x*x;b+=y*y};let correlation=dot/sqrt(max(1e-12,a*b)),candidate=60/(Double(lag)*dt),ratio=log(candidate/prior)/0.15,score=correlation+0.6*exp(-ratio*ratio);if score>best{best=score;bestLag=lag;confidence=correlation}}
  if bestLag>0 && confidence>0.18{let candidate=60/(Double(bestLag)*dt);bpm=bpm==0 || abs(bpm-candidate)>15 ? candidate:bpm*0.7+candidate*0.3}
 }
}
struct BackgroundMotion {
 var x=0.0,y=0.0,speed=0.0
 mutating func advance(dt:Double,base:Double,direction:Double,boost:Double,beat:Double,bpm:Double,paused:Bool){guard !paused else{return};let delta=min(0.1,max(0,dt));speed=base*(1+boost*min(1,max(0,beat))*(bpm>0 ? min(2,max(0.5,bpm/120)):1));let angle=direction*Double.pi/180;x+=cos(angle)*speed*delta;y+=sin(angle)*speed*delta}
}

final class StarMotion {
 static let ring:[SIMD2<Double>]=(0...8).map{let angle=Double($0)*Double.pi/4;return SIMD2(cos(angle),sin(angle))}
 private var x=[Double](repeating:0,count:400),y=[Double](repeating:0,count:400),time=0.0
 static func seed(_ index:UInt32,_ salt:UInt32)->Double{var v=index^salt;v ^= v>>16;v = v &* 0x7feb352d;v ^= v>>15;v = v &* 0x846ca68b;v ^= v>>16;return Double(v&0xffffff)/16777216}
 struct Star {
  let depth,phase,offset,x,y:Double
  let radius:Float
  init(_ i:UInt32) {
   depth=0.55+StarMotion.seed(i,0xa12c)*1.1
   phase=StarMotion.seed(i,0xb45d)*Double.pi*2
   offset=(StarMotion.seed(i,0xc78e)-0.5)*0.85
   x=StarMotion.seed(i,0x1234abcd);y=StarMotion.seed(i,0xbadf00d)
   radius=Float(1.5+StarMotion.seed(i,0xabcdef01)*2)
  }
 }
 static let stars=(0..<400).map{Star(UInt32($0))}
 private var points=[SIMD2<Double>](repeating:.zero,count:400)
 func separate(count:Int,width:Double,height:Double,scale:Double,size:Double){
  for i in 0..<count {
   let p=position(i,width:width,height:height,catSize:size)
   points[i]=SIMD2(p.x,p.y)
   for j in 0..<i {
    let delta=points[i]-points[j],limit=scale*Double(Self.stars[i].radius+Self.stars[j].radius)
    if abs(delta.x)>=limit {continue}
    let d2=delta.x*delta.x+delta.y*delta.y
    if d2>=limit*limit {continue}
    let distance=sqrt(d2),push=(limit-distance)*0.5
    let shift=distance>0 ? delta*(push/distance):SIMD2(push,0)
    x[i]+=shift.x;y[i]+=shift.y;x[j]-=shift.x;y[j]-=shift.y
    points[i]+=shift;points[j]-=shift
   }
  }
 }
 func advance(count:Int,dt:Double,speed:Double,direction:Double,paused:Bool){
  guard !paused else{return}
  let delta=min(0.1,max(0,dt)),angle=direction*Double.pi/180
  time+=delta
  guard speed != 0, delta != 0 else{return}
  for i in 0..<max(0,min(count,400)){
   let star=Self.stars[i],sway=sin(time*(0.22+star.depth*0.2)+star.phase)*0.22
   let heading=angle+star.offset+sway
   x[i]+=cos(heading)*speed*star.depth*delta;y[i]+=sin(heading)*speed*star.depth*delta
  }
 }
 func position(_ index:Int,width:Double,height:Double,catSize:Double=0)->(x:Double,y:Double){func wrap(_ v:Double,_ n:Double)->Double{let r=v.truncatingRemainder(dividingBy:n);return r<0 ? r+n:r}
  // Keep the period stable at every rotation and pulse amplitude.
  let margin=Double(Self.stars[index].radius)*catSize*6.825*1.5*sqrt(2.0)
  return (wrap(Self.stars[index].x*width+x[index]+margin,width+2*margin)-margin,
          wrap(Self.stars[index].y*height+y[index]+margin,height+2*margin)-margin)
 }
}

struct TempoGrid {
 private var count:Int64=0
 private var period=0.0,phase=0.0,pulse=0.0,sinceHit=0.0
 mutating func reset(_ beats:Int64){
  count=beats;period=0;phase=0;pulse=0;sinceHit=0
 }
 mutating func step(_ beat:BeatFrame,dt:Double,bpm:Double,audible:Bool,anchor:Double?=nil)->Double {
  let hit=beat.count>count
  count=beat.count
  guard audible else{
   sinceHit+=dt
   if period>0 && bpm>0 && sinceHit<=period*5{
    phase=(phase+dt/period).truncatingRemainder(dividingBy:1);pulse=0
   }else{reset(count)}
   return 0
  }
  guard (20...400).contains(bpm) else{reset(count);return beat.pulse}
  let next=60/bpm
  if abs(period-next)>next*0.1{reset(count)}
  if period==0{
   guard hit else{return 0}
   period=next;pulse=1;return pulse
  }
  period+=(next-period)*0.1
  phase+=dt/period
  if let target=anchor{let offset=target-phase;phase+=0.35*(offset-offset.rounded())};sinceHit+=dt;pulse*=exp(-dt*9)
  if hit{
   sinceHit=0
   let error=phase-phase.rounded()
   if abs(error)<0.22{phase-=error*0.22}
  }
  if sinceHit>max(1,period*3){reset(count);return 0}
  if phase>=1-1e-9{phase-=1;pulse=1}
  return pulse
 }
}

private final class BassPeriod {
 private var bass=[Double](repeating:0,count:360),wide=[Double](repeating:0,count:360)
 private var scores=[Double](repeating:0,count:182)
 private var head=0,length=0,ticks=0
 private var previous=0.0,tempo=0.0,confidence=0.0
 func apply(_ classic:BeatFrame,_ level:Double,_ flux:Double,_ dt:Double,_ enabled:Bool)->BeatFrame{
  guard enabled,level.isFinite,level>=0 else{
   head=0;length=0;ticks=0;previous=0;tempo=0;confidence=0;return classic
  }
  let envelope=log(1+100*level)
  bass[head]=max(0,envelope-previous);wide[head]=flux
  previous=envelope;head=(head+1)%360;length=min(360,length+1)
  ticks+=1
  if ticks>=24{ticks=0;estimate(dt)}
  guard confidence>=0.45 else{return classic}
  var result=classic;result.bpm=tempo;result.confidence=confidence;return result
 }
 private func estimate(_ dt:Double){
  confidence=0
  guard length>=144,dt>0 else{return}
  let first=max(2,Int(floor(60/(240*dt)))),last=min(90,length/2,Int(ceil(60/(40*dt))))
  guard first<=last else{return}
  let limit=min(last*2,length*2/3)
  for lag in (first-1)...(limit+1){
   var dot=0.0,a=0.0,b=0.0,cross=0.0,x=0.0,y=0.0
   for i in lag..<length{
    let j=(head-i-1+360)%360,k=(j+lag)%360
    dot+=bass[j]*bass[k];a+=bass[j]*bass[j];b+=bass[k]*bass[k]
    cross+=wide[j]*wide[k];x+=wide[j]*wide[j];y+=wide[k]*wide[k]
   }
   scores[lag]=0.8*dot/sqrt(max(1e-8,a*b))+0.2*cross/sqrt(max(1e-12,x*y))
  }
  var best=0.0,peak=0
  for lag in first...last{
   let value=scores[lag]
   if value<0.45 || value<scores[lag-1] || value<scores[lag+1]{continue}
   let support=lag*2<=limit ? scores[lag*2] : value
   var score=0.78*value+0.22*support
   if tempo>0 && abs(60/(dt*Double(lag))-tempo)<4{score+=0.035}
   if score>best*1.14{best=score;peak=lag}
  }
  guard peak>0 else{return}
  let l=scores[peak-1],r=scores[peak+1],center=scores[peak]
  let offset=min(0.5,max(-0.5,0.5*(r-l)/max(1e-8,2*center-l-r)))
  let candidate=min(240.0,max(40.0,60/(dt*(Double(peak)+offset))))
  tempo=abs(tempo-candidate)<5 ? 0.65*tempo+0.35*candidate : candidate
  confidence=min(1,center)
 }
}
