import Foundation

// Same three onset bands, overlap normalization and consensus as Windows.
final class Centurion {
 private let capacity=720
 private var history=[Double](repeating:0,count:2160)
 private var smooth=[Double](repeating:0,count:720)
 private var previous=[Double](repeating:0,count:64)
 private var scores=[Double](repeating:0,count:211), votes=[Double](repeating:0,count:211)
 private var subdivisions=[Double](repeating:0,count:106)
 private var corr=[Double](repeating:0,count:294)
 private var count=0,cursor=0,countdown=0,agreement=0,candidate=0,quiet=0.0,octaveEvidence=0.0
 private(set) var bpm=0.0,confidence=0.0,locked=false

 func reset(){
  count=0;cursor=0;countdown=0;agreement=0;candidate=0;quiet=0;octaveEvidence=0
  bpm=0;confidence=0;locked=false;frames=0;beatTimes.removeAll(keepingCapacity:true);phase=nil
  for i in previous.indices{previous[i]=0}
  for i in votes.indices{votes[i]=0}
 }
 func feed(_ bands:[Float],_ ranges:[ClosedRange<Double>],_ dt:Double,_ identified:Bool){
  frames+=1;phase=nil
  var bass=0.0,mid=0.0,high=0.0,peak=0.0
  for i in 1..<64{
   let hz=ranges[i].upperBound
   if hz<30 || hz>=12500{continue}
   let value=Double(bands[i]),rise=max(0,value-previous[i])
   peak=max(peak,value);previous[i]=value
   if hz<=165{bass+=rise}else if hz<=1800{mid+=rise}else{high+=rise}
  }
  quiet=peak<0.01 ? quiet+dt : 0
  if !locked && quiet>2{reset();return}
  history[cursor]=sqrt(bass);history[capacity+cursor]=sqrt(mid);history[2*capacity+cursor]=sqrt(high)
  cursor=(cursor+1)%capacity;count=min(capacity,count+1)
  guard count>=360 else{return}
  countdown-=1
  if countdown>0{return}
  countdown=120
  trace(dt)
  if locked{return}
  for i in subdivisions.indices{subdivisions[i]=0}
  for i in scores.indices{scores[i]=0}
  for band in 0..<3{accumulate(band,dt)}
  var best=60
  for b in 60...210{
   votes[b]=votes[b]*(identified ? 0.91 : 0.58)+scores[b]
   if votes[b]>votes[best]{best=b}
  }
  let strength=scores[best]
  if best<=105{
   let evidence=subdivisions[best]
   octaveEvidence=octaveEvidence==0 ? evidence : 0.7*octaveEvidence+0.3*evidence
   if scores[2*best]>0.075 && octaveEvidence>0.36{
    best*=2
    let center=best
    for b in (center-1)...min(210,center+1) where votes[b]>votes[best]{best=b}
   }
  }else{octaveEvidence=0}
  if strength<0.12{agreement=0;return}
  agreement=abs(best-candidate)<=1 ? agreement+1 : 1
  candidate=best
  confidence=min(0.96,0.25+strength*0.8+Double(min(agreement,6))*0.05)
  if bpm==0 || agreement>=2{bpm=Double(best)}
  locked=identified && ((agreement>=7 && strength>0.25) || (agreement>=10 && strength>0.17))
 }
 // Short rolling path, with timestamps in seconds from the first analyzed hop.
 private var onset=[Double](repeating:0,count:360),pathScore=[Double](repeating:0,count:360)
 private var predecessor=[Int](repeating:0,count:360),frames=0
 private(set) var beatTimes=[Double](),phase:Double?
 private func trace(_ dt:Double){
  phase=nil;beatTimes.removeAll(keepingCapacity:true)
  guard bpm>0 && confidence>=0.45 else{return}
  let period=60/(bpm*dt),sigma=period/32,n=min(count,360)
  let start=(cursor+capacity-n)%capacity
  func flux(_ i:Int)->Double{
   let k=(start+i)%capacity
   return 0.58*history[k]+0.29*history[capacity+k]+0.13*history[2*capacity+k]
  }
  var peak=0.0,total=0.0
  for i in 0..<n{
   let value=flux(i)
   total+=value
   if i>=30{total-=flux(i-30)}
   onset[i]=max(0,value-total/Double(min(i+1,30)))
   peak=max(peak,onset[i])
  }
  guard peak>0.01 else{return}
  let radius=Int(ceil(3*sigma)),lo=Int((period/2).rounded()),hi=Int((period*2).rounded())
  var tail=n-hi
  for i in 0..<n{
   var local=0.0,norm=0.0,best=0.0
   for j in max(0,i-radius)...min(n-1,i+radius){
    let delta=Double(i-j)/sigma,w=exp(-0.5*delta*delta)
    local+=w*onset[j];norm+=w
   }
   predecessor[i] = -1
   if i>=lo{
    for j in max(0,i-hi)...(i-lo){
     let error=log(Double(i-j)/period)
     let score=pathScore[j]-100*error*error
     if score>best{best=score;predecessor[i]=j}
    }
   }
   pathScore[i]=best+local/(norm*peak)
   if i>=n-hi && pathScore[i]>pathScore[tail]{tail=i}
  }
  var i=tail
  while i>=0{beatTimes.append(Double(frames-n+i)*dt);i=predecessor[i]}
  beatTimes.reverse()
  if beatTimes.count>=4 && pathScore[tail]>1{phase=(Double(n-1-tail)/period).truncatingRemainder(dividingBy:1)}
 }
 private func accumulate(_ band:Int,_ dt:Double){
  let base=band*capacity,limit=min(293,count/2)
  var sum=0.0,energy=0.0
  let start=(cursor+capacity-count)%capacity
  for i in 0..<count{
   let pos=base+(start+i)%capacity
   sum+=history[pos]
   if i>=30{sum-=history[base+(start+i-30)%capacity]}
   let value=max(0,history[pos]-sum/Double(min(i+1,30)))
   smooth[i]=value;energy+=value*value
  }
  if energy<0.0001{return}
  var last=0.0
  for i in 0..<(count-1){
   let current=smooth[i]
   smooth[i]=0.25*(last+2*current+smooth[i+1]);last=current
  }
  for lag in 8...limit{
   var xy=0.0,xx=0.0,yy=0.0

   for x in lag..<count{
    let a=smooth[x],b=smooth[x-lag]
    xy+=a*b;xx+=a*a;yy+=b*b
   }
   corr[lag]=xy/sqrt(xx*yy+1e-12)
  }
  func at(_ lag:Double)->Double{
   let k=Int(lag)
   if k<8 || k>=limit{return 0}
   let x=lag-Double(k)
   if k<9 || k+2>limit{return corr[k]+x*(corr[k+1]-corr[k])}
   let a=corr[k-1],b=corr[k],c=corr[k+1],d=corr[k+2]
   let quadratic=2*a-5*b+4*c-d
   let cubic=3*(b-c)+d-a
   return b+0.5*x*(c-a+x*(quadratic+x*cubic))
  }
  for b in 60...210{
   let p=60/(Double(b)*dt)
   if band>0 && b<=105{
    let sync=min(at(0.5*p),(at(0.25*p)+at(0.75*p))*0.5)
    subdivisions[b]=max(subdivisions[b],band==1 ? 0.9*sync : sync)
   }
   var score=0.5*at(p)+0.25*at(2*p)+0.15*at(3*p)+0.1*at(4*p)
   score-=0.22*at(0.5*p)
   if 8*p+2<Double(limit){score=0.8*score+0.12*at(8*p)+0.08*at(6*p)}
   let prior=log2(Double(b)/120)/0.8
   scores[b]+=(0.88+0.12*exp(-0.5*prior*prior))*(band==0 ? 0.58 : band==1 ? 0.29 : 0.13)*max(0,score-0.12)
  }
 }
}
