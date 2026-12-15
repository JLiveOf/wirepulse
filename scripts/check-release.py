#!/usr/bin/env python3
"""Require complete, matching packages for the active release platforms."""
import hashlib,json,pathlib,subprocess,sys,tarfile,zipfile
root=pathlib.Path(__file__).resolve().parent.parent
version=(root/'VERSION').read_text().strip();folder=pathlib.Path(sys.argv[1])
platforms=set(json.loads((root/'scripts/release-targets.json').read_text()))
assert platforms in ({'windows','macos'},{'windows','linux','linux-deb','macos'}), 'Unsupported release targets'
expected={'BUILD-INFO.json',f'WirePulse-{version}-win-x64-Setup.exe',f'WirePulse-{version}-win-x64.zip',f'WirePulse-{version}-macOS-arm64.zip'}
if 'linux' in platforms:
 expected.update({f'WirePulse-{version}-linux-x64.tar.gz',f'wirepulse_{version}_amd64.deb'})
if '-beta.' not in version:
 expected.add(f'WirePulse-{version}-macOS-arm64.dmg')
actual={p.name for p in folder.iterdir() if p.is_file() and p.name!='SHA256SUMS.txt'}
assert actual==expected,f'Incomplete or unexpected release contents: {actual^expected}'
builds=json.loads((folder/'BUILD-INFO.json').read_text())
commit=subprocess.check_output(['git','rev-parse','HEAD'],cwd=root,text=True).strip()
for name in sorted(expected):
 path=folder/name
 if name=='BUILD-INFO.json':
  import json
  manifest=json.loads(path.read_text());assert set(manifest)==platforms
  assert all(x['version']==version and x['id']==commit and x['sequence']>0 for x in manifest.values())
  continue
 assert path.stat().st_size>100_000,f'Empty package: {name}'
 if name.endswith('.exe'):
  with path.open('rb') as binary:assert binary.read(2)==b'MZ','Invalid Windows installer'
 elif name.endswith('.zip'):
  with zipfile.ZipFile(path) as z:
   assert z.testzip() is None,f'Corrupt ZIP: {name}'
   if 'macOS' in name:
    assert 'WirePulse.app/Contents/MacOS/WirePulse' in z.namelist()
    assert 'WirePulse.app/Contents/Frameworks/Syphon.framework/Versions/A/Syphon' in z.namelist(), 'Missing compiled Syphon Metal framework'
    assert 'WirePulse.app/Contents/Resources/ThirdPartyNotices/Syphon/License.txt' in z.namelist(), 'Missing Syphon license'
    assert json.loads(z.read('WirePulse.app/Contents/Resources/build-info.json'))==builds['macos'],'macOS source identity does not match manifest'
    for resource in ['Setup-intro.wav','Setup-loop.wav','Shutdown.wav','whats-new.json','whats-new-history.json','build-info.json']:assert 'WirePulse.app/Contents/Resources/'+resource in z.namelist(), 'Missing macOS resource: '+resource
    assert 'WirePulse.app/Contents/Resources/Welcome.wav' in z.namelist(), 'Missing macOS welcome audio'
   else:
    assert any(n.endswith('/WirePulse.exe') for n in z.namelist())
    assert json.loads(z.read(next(n for n in z.namelist() if n.endswith('/Assets/build-info.json'))))==builds['windows'],'Windows source identity does not match manifest'
    for resource in ['Setup-intro.wav','Setup-loop.wav','Shutdown.wav','whats-new.json','whats-new-history.json','build-info.json']:assert any(n.endswith('/Assets/'+resource) for n in z.namelist()), 'Missing Windows resource: '+resource
    assert any(n.endswith('/Assets/Welcome.wav') for n in z.namelist()), 'Missing Windows welcome audio'
    for required in ['WindowsSettings/WirePulse.Settings.exe','WindowsSettings/WirePulse.Settings.pri','WirePulseSpout.dll','ThirdPartyNotices/Spout2/LICENSE']:
     assert any(n.endswith('/'+required) for n in z.namelist()),f'Missing WinUI companion resource: {required}'
 elif name.endswith('.tar.gz'):
  with tarfile.open(path) as t:
   for resource in ['Setup-intro.wav','Setup-loop.wav','Shutdown.wav','whats-new.json','whats-new-history.json','build-info.json']:assert any(x.name.endswith('/Assets/'+resource) for x in t.getmembers()), 'Missing Linux resource: '+resource
   assert any(x.name.endswith('/Assets/Welcome.wav') for x in t.getmembers()), 'Missing Linux welcome audio'
   assert json.load(t.extractfile(next(x for x in t.getmembers() if x.name.endswith('/Assets/build-info.json'))))==builds['linux'],'Linux source identity does not match manifest'
   exe=next(x for x in t.getmembers() if x.name.endswith('/WirePulse'));assert exe.mode&0o111,'Linux executable permission missing'
 elif name.endswith('.deb'):
  for field,value in [('Package','wirepulse'),('Architecture','amd64'),('Version',version.replace('-beta.','~beta.').replace('-exp.','~exp.'))]:
   actual_value=subprocess.check_output(['dpkg-deb','--field',str(path),field],text=True).strip()
   assert actual_value==value,f'Debian package {field}: expected {value}, got {actual_value}'
  with subprocess.Popen(['dpkg-deb','--fsys-tarfile',str(path)],stdout=subprocess.PIPE) as archive:
   with tarfile.open(fileobj=archive.stdout,mode='r|') as filesystem:
    identity=None
    executable=False
    for member in filesystem:
     name_in_package=member.name.removeprefix('./')
     if name_in_package=='opt/wirepulse/Assets/build-info.json':
      identity=json.load(filesystem.extractfile(member))
     elif name_in_package=='opt/wirepulse/WirePulse':
      executable=member.isfile() and bool(member.mode&0o111)
   archive.stdout.read()
   assert archive.wait()==0,'Invalid Debian filesystem archive'
   assert identity==builds['linux-deb'],'Debian source identity does not match manifest'
   assert executable,'Debian executable permission missing'
 elif name.endswith('.dmg'):
  with path.open('rb') as image:
   image.seek(-512,2)
   assert image.read(4)==b'koly','Invalid macOS disk image'
def sha256(path):
 with path.open('rb') as stream:return hashlib.file_digest(stream,'sha256').hexdigest()
(folder/'SHA256SUMS.txt').write_text(''.join(sha256(folder/name)+'  '+name+'\n' for name in sorted(expected)))
print('PASS release downloads and build identities are complete; SHA-256 manifest generated')
