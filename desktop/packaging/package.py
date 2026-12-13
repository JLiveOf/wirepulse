#!/usr/bin/env python3
import argparse,pathlib,shutil,zipfile,tarfile,subprocess,hashlib,json
root=pathlib.Path(__file__).resolve().parent.parent
parser=argparse.ArgumentParser()
parser.add_argument('rid',choices=['win-x64','linux-x64'])
parser.add_argument('version')
parser.add_argument('--source',type=pathlib.Path,default=root/'publish')
parser.add_argument('--output',type=pathlib.Path,default=root/'packages')
parser.add_argument('--portable-only',action='store_true')
args=parser.parse_args()
rid,version=args.rid,args.version
output=args.output;output.mkdir(parents=True,exist_ok=True)
name=f'WirePulse-{version}-{rid}'
stage=output/name
if stage.exists():shutil.rmtree(stage)
shutil.copytree(args.source,stage)
linux_notes=root/'Assets/whats-new-linux.json'
if rid.startswith('linux') and linux_notes.exists() and json.loads(linux_notes.read_text())['version']==version:shutil.copy2(linux_notes,stage/'Assets/whats-new.json')
shutil.copy2(root.parent/'README.md',stage/'README.md')
shutil.copy2(root.parent/'README.es.md',stage/'README.es.md')
shutil.copy2(root.parent/'RELEASE.md',stage/'RELEASE.md')
from notices import collect

if rid.startswith('win'):
 (stage/'WirePulse-SafeMode.cmd').write_text('@echo off\r\nstart "" "%~dp0WirePulse.exe" --renderer "CPU (compatibilidad)"\r\n',encoding='ascii')
 shutil.copy2(root/'packaging/windows/install-shell.ps1',stage/'install-shell.ps1')
 collect(root,stage/'ThirdPartyNotices',rid)
 with zipfile.ZipFile(output/(name+'.zip'),'w',zipfile.ZIP_DEFLATED) as archive:
  for path in sorted(stage.rglob('*')):
   if path.is_file():archive.write(path,path.relative_to(output))
 if not args.portable_only: subprocess.run(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',str(root/'packaging/windows/build-installer.ps1'),'-SourceDir',str(stage),'-Version',version,'-OutputDir',str(output)],check=True)
else:
 collect(root,stage/'ThirdPartyNotices',rid)
 with tarfile.open(output/(name+'.tar.gz'),'w:gz') as archive:
  def executable(entry):
   if entry.name == name+'/WirePulse':entry.mode=0o755
   return entry
  archive.add(stage,arcname=name,filter=executable)
 if not args.portable_only:
  package=output/'deb-root'
  if package.exists():raise RuntimeError('Use a clean DEB output directory')
  app=package/'opt'/'wirepulse';app.mkdir(parents=True,exist_ok=True)
  shutil.copytree(stage,app,dirs_exist_ok=True)
  control=package/'DEBIAN';control.mkdir(exist_ok=True)
  deb_version=version.replace('-beta.','~beta.').replace('-exp.','~exp.')
  (control/'control').write_text(f'Package: wirepulse\nVersion: {deb_version}\nArchitecture: amd64\nMaintainer: JLiveOf <noreply@github.com>\nDepends: python3, python3-gi, python3-gi-cairo, gir1.2-gtk-3.0, librsvg2-common, ffmpeg, pulseaudio-utils, playerctl, libx11-6, libxfixes3, libice6, libsm6, libfontconfig1, libwebkit2gtk-4.1-0, libfreetype6, libgl1\nSection: graphics\nPriority: optional\nDescription: Audio-reactive desktop wallpaper\n Shared WirePulse renderer with system audio capture and media metadata.\n')
  launch=package/'usr/share/applications';launch.mkdir(parents=True,exist_ok=True)
  (launch/'wirepulse.desktop').write_text('[Desktop Entry]\nType=Application\nName=WirePulse\nComment=Audio-reactive desktop wallpaper\nExec=/opt/wirepulse/WirePulse\nIcon=wirepulse\nTerminal=false\nCategories=AudioVideo;Graphics;\nStartupNotify=false\nStartupWMClass=WirePulse\n')
  nemo=package/'usr/share/nemo/actions';nemo.mkdir(parents=True,exist_ok=True)
  shutil.copy2(root/'packaging/linux/wirepulse-edit.nemo_action',nemo/'wirepulse-edit.nemo_action')
  for size in (256,1024):
   icons=package/f'usr/share/icons/hicolor/{size}x{size}/apps';icons.mkdir(parents=True,exist_ok=True)
   source=root.parent/'macos/Resources/WirePulse.iconset/icon_256x256.png' if size==256 else root/'Assets/WirePulse.png'
   shutil.copy2(source,icons/'wirepulse.png')
  subprocess.run(['dpkg-deb','--build','--root-owner-group',str(package),str(output/f'wirepulse_{version}_amd64.deb')],check=True)
  shutil.rmtree(package)
shutil.rmtree(stage)
files=sorted(p for p in output.iterdir() if p.is_file() and (p.name.startswith(f'WirePulse-{version}-') or p.name==f'wirepulse_{version}_amd64.deb'))
(output/'SHA256SUMS.txt').write_text(''.join(hashlib.sha256(p.read_bytes()).hexdigest()+'  '+p.name+'\n' for p in files))
print('\n'.join(p.name for p in files))
