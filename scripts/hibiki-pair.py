"""Run the same headless harness in two temporary exports. Use trusted local commits only."""
from pathlib import Path
import json, subprocess, tempfile, zipfile, sys
root=Path(__file__).resolve().parents[1]
refs=['918bba97b477c308bd583bf3138393af7ded6ffd',sys.argv[1] if len(sys.argv)>1 else 'HEAD']
with tempfile.TemporaryDirectory() as work:
    commands=[]
    for i,ref in enumerate(refs):
        d=Path(work)/str(i)
        archive=Path(work)/'source.zip'
        subprocess.run(['git','archive','--format=zip','-o',archive,ref,'VERSION','desktop'],cwd=root,check=True)
        with zipfile.ZipFile(archive) as z:
            z.extractall(d)
        test=Path('desktop/tests/Performance')
        (d/test/'Program.cs').write_bytes((root/test/'Program.cs').read_bytes())
        subprocess.run(['dotnet','build','-c','Release','-v:q'],cwd=d/test,stdout=sys.stderr,check=True)
        commands.append(d/test/'bin/Release/net10.0/Performance.dll')
    for i in ([1,0,0,1] if "--reverse" in sys.argv else [0,1,1,0]):
        out=subprocess.check_output(['dotnet',commands[i],'--paired'],cwd=commands[i].parent,text=True)
        for line in out.splitlines():
            if line.startswith('{'):
                print(json.dumps(dict(ref=refs[i],**json.loads(line))),flush=True)
