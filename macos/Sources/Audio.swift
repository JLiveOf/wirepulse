import Foundation
import CoreAudio
import Accelerate

struct SpectrumSnapshot {
 let bands:[Float],age:Double,frames:UInt64,peak:Float
 let sampleRate:Double,fftSize:Int,binWidthHz:Double,peakFrequencyHz:Double
 let beat:Double,bpm:Double,beatConfidence:Double
 let hitPulse:Double,gridPulse:Double,gridBpm:Double
 func motionPulse(useTempo:Bool)->Double {
  guard age<0.8 else{return 0}
  let pulse=useTempo && gridBpm>0 ? gridPulse:hitPulse
  return min(1,max(0,pulse))*exp(-age*7)
 }
 let leftBands:[Float],rightBands:[Float]
 let ranges:[ClosedRange<Double>]
 func levels(channel:String)->[Float] {
  switch channel {case "left":return leftBands;case "right":return rightBands;default:return bands}
 }
 func onsetPulse(channel:String="both",maximumAge:Double=0.8,decay:Double=7)->Double {
  guard channel != "left",channel != "right",age<maximumAge else{return 0}
  return min(1,max(0,beat))*exp(-age*decay)
 }
 func orbBassLevel(_ levels:[Float])->Float {
  var total:Float=0
  var count=0
  for (index,range) in ranges.enumerated() where range.upperBound>20 && range.lowerBound<160 {
   total += levels[index]
   count += 1
  }
  return total/Float(max(1,count))
 }
 var maximumHz:Double {sampleRate/2}
}
struct MusicAnalysis {
 var rms=0.0,balance=0.0,bass=0.0,mid=0.0,high=0.0,centroid=0.0
 static func measure(_ left:[Float],_ right:[Float],_ power:[Float],_ rate:Double)->MusicAnalysis{
  var l=0.0,r=0.0,bass=0.0,mid=0.0,high=0.0,mass=0.0,moment=0.0
  for i in left.indices{
   let a=Double(left[i]),b=Double(right[i])
   l+=a*a;r+=b*b
  }
  let rms=sqrt((l+r)/(2*Double(left.count)))
  guard rms.isFinite,rms>=0.0001 else{return MusicAnalysis()}
  let width=rate/Double(left.count)
  for i in 1..<power.count{
   let hz=Double(i)*width
   if hz<20{continue}
   if hz>20000{break}
   let p=Double(power[i]),mag=sqrt(p)
   if hz<250{bass+=p}else if hz<4000{mid+=p}else{high+=p}
   mass+=mag;moment+=hz*mag
  }
  let total=bass+mid+high
  guard total.isFinite,total>0 else{return MusicAnalysis()}
  return MusicAnalysis(rms:rms,balance:(sqrt(r)-sqrt(l))/(sqrt(r)+sqrt(l)),bass:bass/total,mid:mid/total,high:high/total,centroid:moment/mass)
 }
 var description:String{
  if rms==0{return L10n.text("Silencio detectado")}
  let side=abs(balance)<0.005 ? L10n.text("Centro estéreo") : L10n.text(balance<0 ? "Canal izquierdo":"Canal derecho")+String(format:" %.0f%%",abs(balance)*100)
  let level=String(format:"RMS %.1f dBFS · ",20*log10(rms))+L10n.text("Balance estéreo")+"   "+side
  let bands=L10n.text("Graves · medios · agudos")+String(format:"   %.0f%% · %.0f%% · %.0f%%",bass*100,mid*100,high*100)
  return level+"\n"+bands+"\n"+L10n.text("Centroide espectral")+String(format:"   %.0f Hz",centroid)
 }
}

final class SpectrumAnalyzer {
 private var metrics=MusicAnalysis(),analysisCountdown=0
 var analysis:MusicAnalysis{lock.lock();defer{lock.unlock()};return metrics}
 private let centurion=Centurion()
 private var trackedSong="",missingSong=0.0
 private var grid=TempoGrid(),song="",tempo=0.0,expiry=0.0,active=true
 var tempoPulses=false
 func playback(_ id:String,_ bpm:Double,_ until:Double,_ playing:Bool){
  if !id.isEmpty && id != trackedSong{centurion.reset();trackedSong=id}
  if id != song{grid.reset(beatTrackerCount);song=id}
  tempo=bpm;expiry=until;active=playing
 }
 private var beatTrackerCount:Int64=0
 private var publishedMotion=(0.0,0.0,0.0)
 var beatTracker=BeatTracker(),publishedBeat=BeatFrame()
 private var fft:vDSP_DFT_Setup?
 private var count=0,rate=0.0,cursor=0,hop=0,hopSize=800
 private var left=[Float](),right=[Float](),window=[Float](),real=[Float](),imag=[Float](),outReal=[Float](),outImag=[Float](),power=[Float]()
 private var starts=[Int](),ends=[Int](),ranges=[ClosedRange<Double>](),windowSum:Float=1
 private var channelPower = [[Float]]()
 private var publishedLeft = [Float](repeating:0,count:64), publishedRight = [Float](repeating:0,count:64)
 private let lock=NSLock()
 private var published=[Float](repeating:0,count:64),lastSample=0.0,frames:UInt64=0,peak:Float=0,peakHz=0.0
 private var publishedRate=0.0,publishedSize=0,publishedRanges=[ClosedRange<Double>]()
 init(){configure(rate:48000)}
 deinit{if let fft=fft{vDSP_DFT_DestroySetup(fft)}}
 // Called while capture is stopped, or on the sole input queue before consuming a new format.
 func configure(rate:Double){
  guard rate.isFinite,rate>=8000,rate<=768000,rate != self.rate else{return}
  if let fft=fft{vDSP_DFT_DestroySetup(fft)}
  analysisCountdown=0;grid.reset(0);centurion.reset();beatTracker=BeatTracker();self.rate=rate;count=8192;while Double(count)<rate/6 && count<65536{count *= 2}
  fft=vDSP_DFT_zop_CreateSetup(nil,vDSP_Length(count),.FORWARD)!;cursor=0;hop=0;hopSize=max(1,Int(rate/60))
  left=[Float](repeating:0,count:count);right=left;window=left;real=left;imag=left;outReal=left;outImag=left;power=[Float](repeating:0,count:count/2+1)
  channelPower = [power,power]
  vDSP_hann_window(&window,vDSP_Length(count),Int32(vDSP_HANN_NORM));windowSum=window.reduce(0,+)
  starts=[Int](repeating:0,count:64);ends=[Int](repeating:0,count:64);ranges.removeAll()
  ends[0]=1;var boundary=1
  for band in 0..<63 {
   let end=band==62 ? count/2+1 : max(boundary+1,min(count/2+1-(62-band),Int(pow(Double(count/2+1),Double(band+1)/63).rounded())))
   starts[band+1]=boundary;ends[band+1]=end;boundary=end
  }
  for band in 0..<64 {
   let low=band==0 ? 0:(Double(starts[band]) - 0.5)*rate/Double(count)
   let high=min(rate/2,(Double(ends[band]) - 0.5)*rate/Double(count))
   ranges.append(low...high)
  }
  lock.lock();publishedMotion=(0,0,0);publishedBeat=BeatFrame();published=[Float](repeating:0,count:64);publishedLeft=published;publishedRight=published;publishedRate=rate;publishedSize=count;publishedRanges=ranges;peak=0;peakHz=0;lastSample=0;lock.unlock()
 }
 func reset() {let previousRate=rate;rate=0;configure(rate:previousRate)}
 func bandIndex(for frequency:Double)->Int {ranges.firstIndex{$0.contains(frequency)} ?? 63}
 private func append(_ l:Float,_ r:Float){
  left[cursor]=l.isFinite ? l:0;right[cursor]=r.isFinite ? r:0;cursor=(cursor+1)%count;hop+=1
  if hop>=hopSize{hop=0;analyze()}
 }
 func ingest(_ samples:UnsafePointer<Float>,frames:Int,channels:Int,rate:Double){
  guard channels>0,frames>0 else{return};configure(rate:rate)
  for f in 0..<frames{append(samples[f*channels],samples[f*channels+(channels>1 ? 1:0)])}
 }
 func ingestPlanar(_ buffers:UnsafeMutableAudioBufferListPointer,rate:Double){
  guard let first=buffers.first,let data=first.mData else{return}
  let channels=max(1,Int(first.mNumberChannels)),frames=Int(first.mDataByteSize)/4/channels;guard frames>0 else{return}
  if buffers.count==1{ingest(data.assumingMemoryBound(to:Float.self),frames:frames,channels:channels,rate:rate);return}
  configure(rate:rate);let second=buffers[1],l=data.assumingMemoryBound(to:Float.self)
  guard let rData=second.mData else{return};let r=rData.assumingMemoryBound(to:Float.self),rc=max(1,Int(second.mNumberChannels)),available=min(frames,Int(second.mDataByteSize)/4/rc)
  for f in 0..<available{append(l[f*channels],r[f*rc])}
 }
 private var estimateBpm = true, bassPulses = false
 func setBeatOptions(estimate:Bool,bass:Bool) {
  guard estimate != estimateBpm || bass != bassPulses else { return }
  if bass != bassPulses { beatTracker = BeatTracker() }
  if estimate != estimateBpm{centurion.reset()}
  estimateBpm = estimate; bassPulses = bass
  lock.lock();publishedMotion=(0,0,0); publishedBeat = BeatFrame(); lock.unlock()
 }
 private func analyze(){
  guard let fft=fft else{return};let half=count/2
  for k in 0...half{power[k]=0}
  for channel in 0..<2{
   for i in 0..<count{real[i]=(channel==0 ? left[(cursor+i)%count]:right[(cursor+i)%count])*window[i]}
   vDSP_DFT_Execute(fft,real,imag,&outReal,&outImag)
   for k in 0...half{let scale:Float=(k==0 || k==half ? 1:2)/windowSum;let level = (outReal[k]*outReal[k]+outImag[k]*outImag[k])*scale*scale;channelPower[channel][k] = level;power[k] += level*0.5}
  }
  analysisCountdown-=1
  if analysisCountdown<=0{
   analysisCountdown=6
   let current=MusicAnalysis.measure(left,right,power,rate)
   lock.lock();metrics=current;lock.unlock()
  }
  var bins=[Float](repeating:0,count:64), leftBins=bins, rightBins=bins
  for band in 0..<64 {
   let binsInBand = starts[band]..<ends[band]
   func level(_ powers:[Float])->Float {
    let average=Double(powers[binsInBand].reduce(0,+))/Double(max(1,binsInBand.count))
    return Float(min(1,max(0,(20*log10(max(1e-7,sqrt(average)))+72)/60)))
   }
   bins[band] = level(power)
   leftBins[band] = level(channelPower[0])
   rightBins[band] = level(channelPower[1])
  }
  var maximum:Float=0;var index=0;for k in 0...half{if power[k]>maximum{maximum=power[k];index=k}}
  let energyBins = bassPulses ? starts[0]..<min(power.count,Int(160 * Double(count) / rate)+1) : power.indices
  let energy=sqrt(power[energyBins].reduce(0.0){$0+Double($1)})
  let dt=Double(hopSize)/rate
  var beat=beatTracker.feed(bands:bins,ranges:ranges,energy:energy,dt:dt,estimateBpm:false,bassOnly:bassPulses)
  missingSong=song.isEmpty ? missingSong+dt : 0
  if missingSong>6 && !trackedSong.isEmpty{centurion.reset();trackedSong=""}
  if estimateBpm{
   if active && (!song.isEmpty || trackedSong.isEmpty){centurion.feed(bins,ranges,dt,!song.isEmpty)}
   beat.bpm=centurion.bpm;beat.confidence=centurion.confidence
  }
  beatTrackerCount=beat.count
  let ciderActive=tempo>0 && ProcessInfo.processInfo.systemUptime<expiry
  let bpm=ciderActive ? tempo : (beat.confidence>=0.45 ? beat.bpm : 0)
  let tick=grid.step(beat,dt:dt,bpm:bpm,audible:active && energy>=0.0001,anchor:active && !ciderActive ? centurion.phase : nil)
  let hit=beat.pulse
  if tempoPulses && bpm>0{beat.pulse=tick}
  lock.lock();publishedMotion=(hit,tick,bpm);publishedBeat=beat;published=bins;publishedLeft=leftBins;publishedRight=rightBins;lastSample=ProcessInfo.processInfo.systemUptime;frames+=1;peak=bins.max() ?? 0;peakHz=Double(index)*rate/Double(count);lock.unlock()
 }
 func snapshot()->SpectrumSnapshot{lock.lock();defer{lock.unlock()};return SpectrumSnapshot(bands:published,age:ProcessInfo.processInfo.systemUptime-lastSample,frames:frames,peak:peak,sampleRate:publishedRate,fftSize:publishedSize,binWidthHz:publishedRate/Double(max(1,publishedSize)),peakFrequencyHz:peakHz,beat:publishedBeat.pulse,bpm:publishedBeat.bpm,beatConfidence:publishedBeat.confidence,hitPulse:publishedMotion.0,gridPulse:publishedMotion.1,gridBpm:publishedMotion.2,leftBands:publishedLeft,rightBands:publishedRight,ranges:publishedRanges)}
}
final class SystemAudio: ObservableObject {
 @Published var status="Audio sin activar"
 @Published var running=false
 @Published var starting=false
 let analyzer=SpectrumAnalyzer()
 @Published var focusMusic = UserDefaults.standard.bool(forKey:"focusMusic") {
  didSet {
   UserDefaults.standard.set(focusMusic,forKey:"focusMusic")
   if requested {start()}
  }
 }
 private var focusTimer:DispatchSourceTimer?
 private var selectedProcesses:[AudioObjectID]?
 var preferredMusicProvider:()->String = {""}
 @Published var estimateBpm = UserDefaults.standard.object(forKey:"estimateBpm") as? Bool ?? true {
  didSet { UserDefaults.standard.set(estimateBpm,forKey:"estimateBpm"); updateBeatOptions() }
 }
 @Published var tempoPulses=UserDefaults.standard.bool(forKey:"tempoPulses"){
  didSet{UserDefaults.standard.set(tempoPulses,forKey:"tempoPulses");updateBeatOptions()}
 }
 func playback(_ id:String,_ bpm:Double,_ until:Double,_ playing:Bool){
  queue.async{self.analyzer.playback(id,bpm,until,playing)}
 }
 @Published var bassPulses = UserDefaults.standard.bool(forKey:"bassPulses") {
  didSet { UserDefaults.standard.set(bassPulses,forKey:"bassPulses"); updateBeatOptions() }
 }
 init() { updateBeatOptions() }
 private func updateBeatOptions() {
  let estimate = estimateBpm, bass = bassPulses, enabled = tempoPulses
  queue.async { self.analyzer.tempoPulses=enabled; self.analyzer.setBeatOptions(estimate:estimate,bass:bass) }
 }
 private var tap:AudioObjectID=0,aggregate:AudioObjectID=0,proc:AudioDeviceIOProcID?
 private var formatListener:AudioObjectPropertyListenerBlock?
 private let queue=DispatchQueue(label:"dev.wirepulse.audio",qos:.userInitiated)
 private let control=DispatchQueue(label:"dev.wirepulse.audio-control",qos:.userInitiated)
 private let stateLock=NSLock();private var generation=0,desired=false
 private func request(_ enabled:Bool)->Int{stateLock.lock();defer{stateLock.unlock()};generation+=1;desired=enabled;return generation}
 private func current(_ token:Int)->Bool{stateLock.lock();defer{stateLock.unlock()};return generation==token && desired}
 var requested:Bool{stateLock.lock();defer{stateLock.unlock()};return desired}
 private func matches(_ token:Int)->Bool{stateLock.lock();defer{stateLock.unlock()};return generation==token}
 private func publish(_ token:Int,_ active:Bool,_ message:String,pending:Bool=false){DispatchQueue.main.async{[weak self] in guard let self=self,self.current(token) else{return};self.running=active;self.starting=pending;self.status=message}}
 func start(){
  let focused=focusMusic,token=request(true)
  publish(token,false,"Iniciando captura · permite el audio del sistema si macOS lo solicita…",pending:true)
  control.async{[weak self] in
   guard let self=self,self.current(token) else{return}
   self.focusTimer?.cancel();self.focusTimer=nil
   self.selectedProcesses=nil
   if focused {
    let timer=DispatchSource.makeTimerSource(queue:self.control)
    timer.schedule(deadline:.now(),repeating:.seconds(1))
    timer.setEventHandler{[weak self] in
     DispatchQueue.main.async{[weak self] in
      guard let self=self,self.current(token) else{return}
      let preferred=self.preferredMusicProvider()
      self.control.async{[weak self] in
       guard let self=self,self.current(token) else{return}
       let ids=ProviderDetection.musicOutput(preferred:preferred)
       guard ids != self.selectedProcesses else{return}
       self.selectedProcesses=ids
       self.startDevice(token,processes:ids)
      }
     }
    }
    self.focusTimer=timer;timer.resume()
   } else {self.startDevice(token,processes:nil)}
  }
 }
 private func startDevice(_ token:Int,processes:[AudioObjectID]?){
  stopDevice()
  queue.sync {analyzer.reset()}
  if processes?.isEmpty == true {
   publish(token,false,"Esperando audio de una aplicación de música",pending:true)
   return
  }
  do{
   let description = processes.map { CATapDescription(stereoMixdownOfProcesses:$0) }
     ?? CATapDescription(stereoGlobalTapButExcludeProcesses:[])
   description.name="WirePulse · audio del sistema";description.uuid=UUID();description.isPrivate=true;description.muteBehavior = .unmuted
   try check(AudioHardwareCreateProcessTap(description,&tap),"Crear captura de audio")
   var format=AudioStreamBasicDescription();var size=UInt32(MemoryLayout<AudioStreamBasicDescription>.size);var address=AudioObjectPropertyAddress(mSelector:kAudioTapPropertyFormat,mScope:kAudioObjectPropertyScopeGlobal,mElement:kAudioObjectPropertyElementMain)
   try check(AudioObjectGetPropertyData(tap,&address,0,nil,&size,&format),"Leer formato")
   guard format.mFormatFlags & kAudioFormatFlagIsFloat != 0,format.mBitsPerChannel==32 else{throw NSError(domain:"WirePulse",code:1,userInfo:[NSLocalizedDescriptionKey:"El dispositivo no proporciona audio Float32 compatible."])}
   let descriptor:[String:Any]=[kAudioAggregateDeviceNameKey:"WirePulse Audio (privado)",kAudioAggregateDeviceUIDKey:"dev.wirepulse.tap.\(UUID().uuidString)",kAudioAggregateDeviceIsPrivateKey:true,kAudioAggregateDeviceTapAutoStartKey:true,kAudioAggregateDeviceTapListKey:[[kAudioSubTapUIDKey:description.uuid.uuidString,kAudioSubTapDriftCompensationKey:true]]]
   try check(AudioHardwareCreateAggregateDevice(descriptor as CFDictionary,&aggregate),"Crear dispositivo privado")
   let rate=format.mSampleRate
   queue.sync {analyzer.configure(rate:rate)}
   try check(AudioDeviceCreateIOProcIDWithBlock(&proc,aggregate,queue){[weak self] _,input,_,_,_ in
    self?.analyzer.ingestPlanar(UnsafeMutableAudioBufferListPointer(UnsafeMutablePointer(mutating:input)),rate:rate)
   },"Conectar analizador")
   try check(AudioDeviceStart(aggregate,proc),"Iniciar captura")
   guard current(token) else{stopDevice();return}
   publish(token,true,"PCM Float32 · \(Int(rate)) Hz · FFT \(analyzer.snapshot().fftSize)")
   let observedTap=tap
   let listener:AudioObjectPropertyListenerBlock={ [weak self] _,_ in
    self?.control.async{[weak self] in guard let self=self,self.current(token),self.tap==observedTap else{return};self.startDevice(token,processes:processes)}
   }
   formatListener=listener
   AudioObjectAddPropertyListenerBlock(tap,&address,.main,listener)
  }catch{stopDevice();publish(token,false,error.localizedDescription+". Revisa Privacidad y seguridad → Grabación de audio del sistema.")}
 }
 func stop(){let token=request(false);DispatchQueue.main.async{[weak self] in guard let self=self,self.matches(token) else{return};self.running=false;self.starting=false;self.status="Audio detenido"};control.async{[weak self] in self?.focusTimer?.cancel();self?.focusTimer=nil;self?.stopDevice();self?.queue.sync {self?.analyzer.reset()}}}
 private func stopDevice(){if let listener=formatListener,tap != 0{var address=AudioObjectPropertyAddress(mSelector:kAudioTapPropertyFormat,mScope:kAudioObjectPropertyScopeGlobal,mElement:kAudioObjectPropertyElementMain);AudioObjectRemovePropertyListenerBlock(tap,&address,.main,listener)};formatListener=nil;if let proc=proc,aggregate != 0{AudioDeviceStop(aggregate,proc);AudioDeviceDestroyIOProcID(aggregate,proc)};proc=nil;if aggregate != 0{AudioHardwareDestroyAggregateDevice(aggregate);aggregate=0};if tap != 0{AudioHardwareDestroyProcessTap(tap);tap=0}}
 private func check(_ code:OSStatus,_ action:String)throws{if code != noErr{throw NSError(domain:"WirePulse",code:Int(code),userInfo:[NSLocalizedDescriptionKey:"\(action): error \(code)"])}}
}
