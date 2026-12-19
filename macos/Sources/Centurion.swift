import Foundation

// Same three onset bands, overlap normalization and consensus as Windows.
final class Centurion {
 private let capacity=720
 private var history=[Double](repeating:0,count:2160)
 private var previous=[Double](repeating:0,count:64)
 private var scores=[Double](repeating:0,count:211), votes=[Double](repeating:0,count:211)
 private var subdivisions=[Double](repeating:0,count:106)
 private var corr=[Double](repeating:0,count:294)
 private var count=0,cursor=0,countdown=0,agreement=0,candidate=0,quiet=0.0
 private(set) var bpm=0.0,confidence=0.0,locked=false

 func reset(){
  count=0;cursor=0;countdown=0;agreement=0;candidate=0;quiet=0
  bpm=0;confidence=0;locked=false
  for i in previous.indices{previous[i]=0}
  for i in votes.indices{votes[i]=0}
 }
 func feed(_ bands:[Float],_ ranges:[ClosedRange<Double>],_ dt:Double,_ identified:Bool){
  if locked{return}
  var bass=0.0,mid=0.0,high=0.0,peak=0.0
  for i in 1..<64{
   let hz=ranges[i].upperBound
   if hz<30 || hz>=12500{continue}
   let value=Double(bands[i]),rise=max(0,value-previous[i])
   peak=max(peak,value);previous[i]=value
   if hz<=165{bass+=rise}else if hz<=1800{mid+=rise}else{high+=rise}
  }
  quiet=peak<0.01 ? quiet+dt : 0
  if quiet>2{reset();return}
  history[cursor]=sqrt(bass);history[capacity+cursor]=sqrt(mid);history[2*capacity+cursor]=sqrt(high)
  cursor=(cursor+1)%capacity;count=min(capacity,count+1)
  guard count>=360 else{return}
  countdown-=1
  if countdown>0{return}
  countdown=120
  for i in subdivisions.indices{subdivisions[i]=0}
  for i in scores.indices{scores[i]=0}
  for band in 0..<3{accumulate(band,dt)}
  var best=60
  for b in 60...210{
   votes[b]=votes[b]*(identified ? 0.91 : 0.58)+scores[b]
   if votes[b]>votes[best]{best=b}
  }
  let strength=scores[best]
  if best<=105 && scores[2*best]>0.08 && subdivisions[best]>0.38{best*=2}
  if strength<0.12{agreement=0;return}
  agreement=abs(best-candidate)<=1 ? agreement+1 : 1
  candidate=best
  confidence=min(0.96,0.25+strength*0.8+Double(min(agreement,6))*0.05)
  if bpm==0 || agreement>=2{bpm=Double(best)}
  locked=identified && agreement>=7 && strength>0.25
 }
 private func accumulate(_ band:Int,_ dt:Double){
  let base=band*capacity,limit=min(293,count/2)
  var mean=0.0
  for i in 0..<count{mean+=history[base+i]}
  mean/=Double(count)
  if mean<0.003{return}
  for lag in 8...limit{
   var xy=0.0,xx=0.0,yy=0.0
   var x=(cursor+capacity-1)%capacity,y=(x+capacity-lag)%capacity
   for _ in lag..<count{
    let a=max(0,history[base+x]-mean),b=max(0,history[base+y]-mean)
    xy+=a*b;xx+=a*a;yy+=b*b
    x-=1;y-=1
    if x<0{x=capacity-1}
    if y<0{y=capacity-1}
   }
   corr[lag]=xy/sqrt(xx*yy+1e-12)
  }
  func at(_ lag:Double)->Double{
   let k=Int(lag)
   if k<8 || k>=limit{return 0}
   return corr[k]+(lag-Double(k))*(corr[k+1]-corr[k])
  }
  for b in 60...210{
   let p=60/(Double(b)*dt)
   if band==2 && b<=105{subdivisions[b]=min(at(0.5*p),(at(0.25*p)+at(0.75*p))*0.5)}
   var score=0.5*at(p)+0.25*at(2*p)+0.15*at(3*p)+0.1*at(4*p)
   score-=0.22*at(0.5*p)
   scores[b]+=(band==0 ? 0.58 : band==1 ? 0.29 : 0.13)*max(0,score-0.12)
  }
 }
}
