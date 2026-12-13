"""Run Swift production timing expressions only. No UI, accounts or network."""
from pathlib import Path
import tempfile, subprocess
root=Path(__file__).resolve().parents[3]
source=(root/'macos/Sources/Lyrics.swift').read_text(encoding="utf8")
def section(start,end):
    return source[source.index(start):source.index(end,source.index(start))]
types=section('struct LyricLine','actor LyricsService')
motion=section('struct LyricMotion','private final class LyricTextLayout')
lab=r"""
for period in [3.0,0.301,0.151,0.047] {
 var lines=[LyricLine]()
 for i in 0..<240 {
  let t=0.007+Double(i)*period
  lines.append(LyricLine(start:t,end:t+period,text:"a b",words:[
   LyricWord(start:t,end:t+0.012,text:"a"),LyricWord(start:t+0.021,end:t+0.039,text:"b")]))
 }
 let duration=240*period+0.007
 let motion=LyricMotion(lines:lines,duration:duration)
 let frames=Int(ceil(60*period*240))+4
 let clock=(0..<frames).map{min(duration,Double($0)/60)}
 var errors=[Double](), words=[Double](), last=0, word = -1
 var lag=0.0, steps=0, sum=0.0, peak=0.0,prev=0.0
 for t in clock {
  let state=motion.position(at:t)
  let expected=lines.lastIndex{$0.start<=t} ?? -1
  precondition(state.row==expected+1)
  let distance=abs(state.focus-prev)
  peak=max(peak,distance)
  prev=state.focus
  if expected<0 {continue}
  let l=lines[expected]
  if last != state.row { errors.append((t-l.start)*1000); last=state.row }
  lag=max(lag,Double(state.row)-state.focus)
  if state.focus<Double(state.row) {steps+=1}
  for (n,w) in l.words.enumerated() where w.start<=t && word<expected*2+n {
   words.append((t-w.start)*1000); word=expected*2+n
  }
 }
 precondition(errors.count==240 && words.count==480)
 let start=ProcessInfo.processInfo.systemUptime
 for _ in 0..<100 {
  for t in clock {sum+=motion.position(at:t).focus}
 }
 let ns=(ProcessInfo.processInfo.systemUptime-start)*1e9/Double(frames*100)
 print(period,errors.max()!,words.max()!,steps,peak,lag,ns,sum)
}
"""
with tempfile.TemporaryDirectory() as d:
    src=Path(d)/'main.swift'
    if 'func progress(at' in types:
        lab+=r"""
let cues=SongLyrics.lrc("[offset:+200]\n[00:01,25]a\n[00:02.00]b\n[00:02.00]c\n[00:03.00]\n[00:05.00]d")
precondition(cues.map{$0.text}==["a","c","d"] && cues[0].start==1.45)
let seek=LyricMotion(lines:cues,duration:20)
precondition([0.0,1.45,2.2,4,5.25,2.2,0].map{seek.position(at:$0).row}==[0,1,2,3,4,2,0])
let w=LyricWord(start:1,end:1.012,text:"a")
precondition(abs(w.progress(at:1.006)-0.5)<1e-8 && w.progress(at:2)==1)
print("PASS native LRC offset, equal stamps, gap, seek and word progress")
"""
    src.write_text("import Foundation\n"+types+motion+lab,encoding='utf8')
    binary=Path(d)/'lab'
    subprocess.run(['swiftc','-O',str(src),'-o',str(binary)],check=True)
    subprocess.run([str(binary)],check=True)
