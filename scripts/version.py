#!/usr/bin/env python3
"""Keep the Windows/Linux assembly, macOS bundle and release tag in sync."""
import json,pathlib,plistlib,re,sys,xml.etree.ElementTree as ET
root=pathlib.Path(__file__).resolve().parent.parent
version=(root/'VERSION').read_text().strip()
desktop_beta=bool(re.fullmatch(r'\d+\.\d+\.\d+-beta\.[1-9]\d*',version))
experimental=bool(re.fullmatch(r'\d+\.\d+\.\d+-exp\.[1-9]\d*',version))
if not desktop_beta and not experimental and not re.fullmatch(r'\d+\.\d+\.\d+',version):raise SystemExit('VERSION must be major.minor.patch or a numbered desktop beta or experimental build')
project=root/'desktop/WirePulse.csproj';plist=root/'macos/Resources/Info.plist'
info=plistlib.loads(plist.read_bytes())
companion=root/'desktop/WindowsSettings/WirePulse.Settings.csproj'
assert '../../VERSION' in ET.parse(companion).findtext('.//Version'), 'WinUI companion must read the central VERSION'
if '--check' in sys.argv:
 notes=json.loads((root/'desktop/Assets/whats-new.json').read_text(encoding='utf8'))
 assert notes['version']==version,'Update Assets/whats-new.json and the English translations for this release'
 assert 1<=len(notes['features'])<=8 and all(x.get('title') and x.get('description') for x in notes['features']), 'Release notes need feature titles and descriptions'
 catalog=json.loads((root/'desktop/Assets/en.json').read_text(encoding='utf8'))
 assert all(x['title'] in catalog and x['description'] in catalog for x in notes['features']), 'Translate the release notes into English'
 history=json.loads((root/'desktop/Assets/whats-new-history.json').read_text(encoding='utf8'))
 checkpoints=[item['checkpoint'] for item in history if 'checkpoint' in item]
 releases=[tuple(map(int,item['release'].split('.'))) for item in history if 'release' in item]
 assert releases==sorted(releases,reverse=True) and all(item.get('release')!=version for item in history), 'Keep prior releases newest first'
 assert checkpoints==sorted(set(checkpoints),reverse=True), 'Order news history from newest to oldest without duplicate checkpoints'
 assert set(range(1,16)).issubset(checkpoints), 'Preserve experimental checkpoints 001 to 015 in news history'
 assert all(item.get('title') in catalog and item.get('description') in catalog for item in history), 'Translate all history entries into English'
 assert '../VERSION' in ET.parse(project).findtext('.//Version'), 'Desktop project must read VERSION'
 assert info['CFBundleShortVersionString']==version and info['CFBundleVersion']==version,'macOS version does not match VERSION'
else:
 info['CFBundleShortVersionString']=info['CFBundleVersion']=version;plist.write_bytes(plistlib.dumps(info,sort_keys=False))
print(version)
