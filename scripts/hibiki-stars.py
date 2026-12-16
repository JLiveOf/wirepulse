"""Compare actual StarMotion sources at two revisions, offline, without opening WirePulse."""
import json, pathlib, subprocess, sys, tempfile, statistics
root = pathlib.Path(__file__).resolve().parents[1]
mac = sys.platform == 'darwin'
def source(ref, path):
    return subprocess.check_output(['git','show',ref+':'+path],cwd=root).decode()
def build(ref, d):
    d.mkdir()
    static = '--static' in sys.argv
    if mac:
        code = source(ref,'macos/Sources/Beat.swift').split('final class StarMotion {')[1].split('\n}')[0]
        (d/'main.swift').write_text("""import Foundation
final class StarMotion {""" + code + """
}
let stars=StarMotion()
var hash:UInt64=0
var times=[UInt64]()
times.reserveCapacity(12000)
for f in 0..<12000 {
 let t=DispatchTime.now().uptimeNanoseconds
 stars.advance(count:400,dt:1.0/60,speed:f<11000 ? 0:45,direction:143,paused:f%71==0)
 for i in 0..<400 {
  let p=stars.position(i,width:1920,height:1080)
  hash=(hash &* 31 &+ p.x.bitPattern) &* 31 &+ p.y.bitPattern
 }
 if f>=2000 {times.append(DispatchTime.now().uptimeNanoseconds-t)}
}
times.sort()
print(hash,times[5000],times[9500],times[9900])
""".replace("f<11000 ? 0:45","f<11000 ? 0:45" if static else "45"))
        subprocess.run(['xcrun','swiftc','-O','main.swift','-o','bench'],cwd=d,check=True)
        return [str(d/'bench')]
    wrap = source(ref,'desktop/Rendering/SpaceBackground.cs').split('public static double Wrap')[1]
    wrap = wrap.split(';')[0]+';' if '=>' in wrap.splitlines()[0] else wrap.split('\n }')[0]+'}'
    (d/'Stars.cs').write_text(source(ref,'desktop/Rendering/StarMotion.cs')+
        'static class SpaceBackground { public static double Wrap'+wrap+' }')
    (d/'bench.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><OutputType>Exe</OutputType></PropertyGroup></Project>')
    (d/'Program.cs').write_text("""using System.Diagnostics;
var stars=new WirePulse.StarMotion();
var times=new double[10000];
ulong hash=0;
for(int f=0;f<12000;f++){
 long t=Stopwatch.GetTimestamp();
 stars.Advance(400,1d/60,f<11000 ? 0:45,143,f%71==0);
 for(int i=0;i<400;i++){
  var p=stars.Position(i,1920,1080);
  hash=(hash*31+BitConverter.DoubleToUInt64Bits(p.X))*31+BitConverter.DoubleToUInt64Bits(p.Y);
 }
 if(f>=2000) times[f-2000]=Stopwatch.GetElapsedTime(t).TotalNanoseconds;
}
Array.Sort(times);
Console.WriteLine($"{hash} {times[5000]:F0} {times[9500]:F0} {times[9900]:F0}");
""".replace("f<11000 ? 0:45","f<11000 ? 0:45" if static else "45"))
    subprocess.run(['dotnet','build','-c','Release','-v:q'],cwd=d,check=True,stdout=sys.stderr)
    return ['dotnet',str(d/'bin/Release/net10.0/bench.dll')]
with tempfile.TemporaryDirectory() as tmp:
    refs=['918bba97b477c308bd583bf3138393af7ded6ffd',next((a for a in sys.argv[1:] if a!='--static'),'HEAD')]
    cmds=[build(r,pathlib.Path(tmp)/str(i)) for i,r in enumerate(refs)]
    rows=[[],[]]
    hashes=set()
    for i in [0,1,1,0]*3:
        h,*values=map(int,subprocess.check_output(cmds[i]).split())
        hashes.add(h)
        rows[i].append(values)
    if len(hashes)!=1: raise SystemExit('Coordinate mismatch')
    print(json.dumps(dict(hash=str(h),refs=refs,median_ns_p50_p95_p99=[[statistics.median(c) for c in zip(*r)] for r in rows])))
