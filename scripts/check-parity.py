#!/usr/bin/env python3
"""Fail CI if shared controls and native Swift ranges drift between platforms."""
import json,pathlib,re,subprocess,sys
root=pathlib.Path(__file__).resolve().parent.parent
specs=json.loads((root/'desktop/Assets/controls.json').read_text(encoding='utf8'))
swift=(root/'macos/Sources/Configuration.swift').read_text(encoding='utf8')
mac={key:(group,kind,args) for key,group,kind,args in re.findall(r'\.init\(id:"([^"]+)",title:"[^"]+",group:"([^"]+)",kind:\.(\w+)(?:\(([^)]+)\))?\)',swift)}
for spec in specs:
 if spec.get('desktopOnly'):continue
 key=spec['key'];assert key in mac,f'macOS is missing {key}'
 group,kind,args=mac[key];assert group==spec['group'],f'{key}: group mismatch'
 assert kind==spec['kind'] or (kind,spec['kind']) in [('toggle','bool'),('image','file')],f'{key}: control mismatch {kind}/{spec["kind"]}'
 if kind=='slider':assert [float(x) for x in args.split(',')]==[spec['min'],spec['max'],spec['step']],f'{key}: range mismatch {args}'
defaults=dict(re.findall(r'"([^"]+)":(-?\d+(?:\.\d+)?)',swift[swift.index('static let defaults:'):swift.index('@Published var values:')]))
for spec in specs:
 if spec['key'] in defaults:assert float(defaults[spec['key']])==float(spec['value']),f"{spec['key']}: default mismatch"
providers=['Automático','Ninguno','Apple Music','Spotify','Cider']
for source in ['desktop/Editor/EditorWindow.cs','desktop/WindowsSettings/NativeEditorShell.cs','macos/Sources/Editor.swift']:
 text=(root/source).read_text(encoding='utf8')
 for provider in providers:assert '"'+provider+'"' in text,f'{source}: provider missing {provider}'
for source in ['desktop/WindowsSettings/SettingsWindow.cs','desktop/SettingsWindow.cs','macos/Sources/Settings.swift']:
 text=(root/source).read_text(encoding='utf8')
 for group in ['Audio','Conexiones de terceros','Rendimiento','Inicio']:assert '"'+group+'"' in text,f'{source}: page missing {group}'
subprocess.run([sys.executable,str(root/'scripts/version.py'),'--check'],check=True,capture_output=True)
print(f'PASS {len(specs)} shared controls, settings pages, slider ranges/steps and five providers in all editors')

for file in ["desktop/SettingsWindow.cs","desktop/WindowsSettings/SettingsWindow.cs","macos/Sources/Settings.swift","desktop/WelcomeWindow.cs","macos/Sources/Welcome.swift"]:
 assert "Mostrar la splash en cada inicio" in (root/file).read_text(encoding='utf8'), "Missing splash preference: "+file
print("PASS splash preference in initial setup and all three settings UIs")

# GTK uses the same specification-driven rows, with native category icons.
import ast
gtk=ast.parse((root/'desktop/LinuxUI/native.py').read_text(encoding='utf8'))
constants={n.targets[0].id:ast.literal_eval(n.value) for n in gtk.body if isinstance(n,ast.Assign) and isinstance(n.targets[0],ast.Name) and n.targets[0].id in ('GROUPS','ICONS','LAYOUT')}
assert constants['GROUPS']==['Audio','Conexiones de terceros','Rendimiento','Estadísticas técnicas','Inicio','Zona de peligro']
assert set(constants['GROUPS']).issubset(constants['ICONS']), 'GTK category icon missing'
assert any(isinstance(n,ast.List) and all(isinstance(v,ast.Constant) for v in n.elts) and [v.value for v in n.elts]==providers for n in ast.walk(gtk)), 'GTK media providers differ'
print('PASS GTK categories, per-category icons and shared provider choices')

editors={
 'Windows':(root/'desktop/WindowsSettings/NativeEditorShell.cs').read_text(encoding='utf8'),
 'Linux':(root/'desktop/LinuxUI/native.py').read_text(encoding='utf8'),
 'macOS':(root/'macos/Sources/Editor.swift').read_text(encoding='utf8'),
}
for platform,source in editors.items():
 assert 'Pulso basado en sonido' not in source, platform+' editor still exposes the superseded BPM pulse mode'
 assert all(label in source for label in ['Gradiente de portada','Gradiente personalizado','Foto/Video']), platform+' editor is missing background modes'
print('PASS background modes and stable pulse controls across all three editors')

workflow=(root/'.github/workflows/release.yml').read_text(encoding='utf8')
assert 'macos:\n    needs: version\n    runs-on:' in workflow, 'macOS must build for beta releases too'
targets=set(json.loads((root/'scripts/release-targets.json').read_text()))
assert targets in ({'windows','macos'},{'windows','linux','linux-deb','macos'}), 'Release targets must include Windows and macOS and pair the Linux packages'
for script in ('build-info.py','check-release.py'):
 assert 'release-targets.json' in (root/'scripts'/script).read_text(), 'Packaging and validation must use the same release targets'
assert "expected.remove(f'WirePulse-{version}-macOS-arm64.zip')" not in (root/'scripts/check-release.py').read_text(), 'Release validation must require macOS'
print('PASS release packaging requires every active platform from one source revision')
