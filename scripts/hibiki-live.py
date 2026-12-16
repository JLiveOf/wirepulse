"""Sample an operator-prepared scene. Only allowlisted counters leave the status file."""
import argparse, json, os, time, subprocess, sys
from pathlib import Path
scenes="empty orb spectrum stars mesh gradient images gif video lyrics card widgets complex multi editor-open editor-closed covered obs idle".split()
parser=argparse.ArgumentParser()
parser.add_argument("scene",choices=scenes)
parser.add_argument("--seconds",type=int,default=30)
parser.add_argument("--layout",required=True,help="Non-personal fixture ID, identical across runs")
args=parser.parse_args()
mac=sys.platform=="darwin"
path=(Path.home()/"Library/Application Support" if mac else Path(os.environ["APPDATA"]))/"WirePulse/status.json"

def processes():
    if mac:
        rows=subprocess.check_output(["ps","-axo","pid=,time=,rss=,comm="],text=True)
        for row in rows.splitlines():
            pid,cpu,rss,name=row.split(None,3)
            if "WirePulse" not in name: continue
            seconds=0
            for part in cpu.split(":"): seconds=seconds*60+float(part)
            yield int(pid),seconds,int(rss)*1024,Path(name).name
    else:
        raw=subprocess.check_output(["powershell.exe","-NoProfile","-Command",
            "Get-Process WirePulse* | Select-Object Id,CPU,WorkingSet64,ProcessName | ConvertTo-Json -Compress"],text=True)
        rows=json.loads(raw)
        for row in rows if isinstance(rows,list) else [rows]:
            yield row["Id"],row["CPU"],row["WorkingSet64"],row["ProcessName"]

def snapshot():
    rows=list(processes())
    if not rows: raise SystemExit("No WirePulse processes")
    return time.monotonic(),rows

start,initial=snapshot()
last=0
samples=[]
while time.monotonic()-start<args.seconds:
    time.sleep(1)
    try:
        stamp=path.stat().st_mtime
        if stamp==last or time.time()-stamp>5: continue
        data=json.loads(path.read_bytes())
        last=stamp
        samples.append([{k:d.get(k) for k in ("refreshHz","targetFps","scheduledFps","renderedFps","drawMs","updateCpuMs","paused","suspendedFullscreen")} for d in data["displays"]])
    except (OSError,ValueError,KeyError): continue
end,final=snapshot()
before={p:c for p,c,_,_ in initial}
if before.keys()!={p for p,_,_,_ in final}: raise SystemExit("Process set changed, repeat")
usage=[dict(process=name,cpuPercent=(c-before[p])*100/(end-start)/os.cpu_count(),rssMiB=b/1048576) for p,c,b,name in final]
gpu=None
if not mac:
    query="""$ErrorActionPreference='Stop'
    Get-CimInstance Win32_PerfFormattedData_GPUPerformanceCounters_GPUProcessMemory |
      Select-Object Name,DedicatedUsage,SharedUsage | ConvertTo-Json -Compress"""
    try:
        counters=json.loads(subprocess.check_output(["powershell.exe","-NoProfile","-Command",query],text=True))
        items=[r for r in (counters if isinstance(counters,list) else [counters])
               if any(r["Name"].startswith(f"pid_{pid}_") for pid in before)]
        if items:
            gpu={key:sum(r[key] for r in items) for key in ("DedicatedUsage","SharedUsage")}
    except (ValueError,subprocess.CalledProcessError):
        pass
print(json.dumps(dict(scene=args.scene,fixture=args.layout,seconds=end-start,processes=usage,
    totalAppCpuPercent=sum(i['cpuPercent'] for i in usage),displays=samples,
    presentedFps=None,gpuBytes=gpu,decoderActivity=None,audioCaptureCount=None,
    editorOpenMs=None,inputLatencyMs=None)))
