"""Create the legal payload before packaging/signing. No network access."""
import csv, hashlib, json, pathlib, re, shutil, sys
import xml.etree.ElementTree as ET

Path = pathlib.Path
DOCS = ['ASSET-LICENSES.md', 'THIRD-PARTY-NOTICES.md', 'PRIVACY.md', 'PRIVACY.es.md',
        'TERMS.md', 'TERMS.es.md', 'SECURITY.md', 'FFMPEG.md']


def digest(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(chunk)
    return h.hexdigest()


def packages(root, stage):
    projects = [(root, stage, 'WirePulse')]
    if (stage / 'WirePulse.exe').exists():
        projects.append((root / 'WindowsSettings', stage / 'WindowsSettings', 'WirePulse.Settings'))
    for project, output, name in projects:
        assets = json.loads((project / 'obj/project.assets.json').read_bytes())
        deps = json.loads((output / (name + '.deps.json')).read_bytes())
        target = deps['targets'][deps['runtimeTarget']['name']]
        folders = list(map(Path, assets['packageFolders']))
        win = (stage / 'WirePulse.exe').exists()
        direct = {n.lower() for t, f in assets['project']['frameworks'].items()
                  if ('windows' in t) == win for n in f.get('dependencies', {})}
        keys = set(target)
        for t, libs in assets['targets'].items():
            if '/' not in t and ('windows' in t) == win:
                keys.update(libs)
        for key in sorted(keys):
            package, version = key.split('/')
            package = package.removeprefix('runtimepack.')
            if package in ('WirePulse', 'WirePulse.Settings'):
                continue
            folder = next((p / package.lower() / version for p in folders
                           if (p / package.lower() / version).is_dir()), None)
            files = [Path(f).name for group in ('runtime', 'native', 'resources')
                     for f in target.get(key, {}).get(group, {})]
            scope = 'payload' if any((output / f).is_file() for f in files) else (
                'manifest' if key in target else 'restore')
            yield name, package, version, folder, scope, package.lower() in direct


def reading_copy(legal, notices):
    """Provide plain, selectable documents. Preserve all originals separately."""
    pages = []
    def add(es, en, path, language='', raw=False):
        data = path.read_bytes()
        body = data.decode('utf-16' if data.startswith((b'\xff\xfe', b'\xfe\xff')) else 'utf-8-sig', errors='replace')
        if not raw:
            body = re.sub(r'^#{1,6}\s+|^~~~.*$', '', body, flags=re.M)
            body = re.sub(r'\[([^]]+)\]\(([^)]+)\)', r'\1 (\2)', body)
            body = re.sub(r'^\|[-| :]+\|\s*$', '', body, flags=re.M)
            body = re.sub(r'^\|(.+)\|$', lambda m: '   ·   '.join(x.strip() for x in m[1].split('|')), body, flags=re.M)
            body = re.sub(r'^[*-] ', '• ', body.replace('**', '').replace('\x60', ''), flags=re.M)
        pages.append(dict(es=es, en=en, language=language, body=body.strip()))

    for lang in ('es', 'en'):
        suffix = '.es.md' if lang == 'es' else '.md'
        add('Privacidad', 'Privacy', legal / ('PRIVACY'+suffix), lang)
        add('Condiciones de uso', 'Terms of use', legal / ('TERMS'+suffix), lang)
    add('Licencias de terceros', 'Third-party notices', legal/'THIRD-PARTY-NOTICES.md')
    add('Recursos y autoría', 'Media and authorship', legal/'ASSET-LICENSES.md')
    add('Seguridad', 'Security', legal/'SECURITY.md')
    add('Vídeo y FFmpeg', 'Video and FFmpeg', legal/'FFMPEG.md')
    if notices.exists():
        add('Componentes', 'Components', notices/'COMPONENTS.txt', raw=True)
        for file in sorted(notices.rglob('*')):
            if not file.is_file() or file.name == 'COMPONENTS.txt' or file.suffix.lower() not in ('','.txt','.md'):
                continue
            label = ' · '.join(file.relative_to(notices).parts)
            add(label, label, file, raw=True)
    (legal/'reader.json').write_text(json.dumps(pages, ensure_ascii=False), encoding='utf8')


def collect(root, destination, rid):
    stage = destination.parent
    legal = stage / 'Legal'
    legal.mkdir(exist_ok=True)
    for doc in DOCS:
        shutil.copy2(root.parent / doc, legal / doc)
    shutil.copy2(root.parent / 'docs/legal/assets.csv', legal / 'assets.csv')
    components, rows, index = {}, [], []
    if rid != 'osx-arm64':
        shutil.copytree(root / 'ThirdParty', destination, dirs_exist_ok=True)
        for name, pkg, version, folder, scope, direct in packages(root, stage):
            key = pkg + '/' + version
            fields = {}
            copies = destination / (pkg + '-' + version)
            if folder:
                for spec in folder.glob('*.nuspec'):
                    for node in ET.parse(spec).iter():
                        tag = node.tag.split('}')[-1]
                        if tag in ('copyright', 'license', 'licenseUrl', 'repository', 'projectUrl'):
                            fields[tag] = (node.get('url') or node.text or '').strip()
                for path in folder.rglob('*'):
                    if (path.is_file() and re.search('licen[cs]e|notice|copying|attribution', path.name, re.I)
                            and path.suffix.lower() in ('', '.md', '.txt', '.html', '.rtf', '.xml')):
                        copies.mkdir(exist_ok=True)
                        shutil.copy2(path, copies / '_'.join(path.relative_to(folder).parts))
            license_name = fields.get('license') or 'REVIEW'
            rows.append([name, pkg, version, scope, direct, license_name, copies.exists(),
                         fields.get('repository', ''), fields.get('licenseUrl', '')])
            index.append(key + '\n' + '\n'.join(k + ': ' + v for k, v in fields.items()) + '\n')
            if scope != 'restore':
                components[key] = dict(type='library', name=pkg, version=version,
                                       purl='pkg:nuget/' + key)
                if license_name != 'REVIEW':
                    components[key]['licenses'] = [{'license': {'name': license_name}}]
        (destination / 'COMPONENTS.txt').write_text('\n'.join(index), encoding='utf8')
    with (legal / 'inventory.csv').open('w', newline='', encoding='utf8') as out:
        writer = csv.writer(out)
        writer.writerow(['project', 'package', 'version', 'evidence', 'direct', 'license', 'copies', 'repository', 'terms'])
        writer.writerows(rows)
    reading_copy(legal, destination)
    base = stage.parent if rid == 'osx-arm64' else stage
    for p in sorted(base.rglob('*')):
        if re.fullmatch(r'VideoDecoder|ff(?:mpeg|probe|play)(?:\.exe)?|(?:lib)?av(codec|format|util)[-.\d]*\.(dll|so|dylib).*', p.name, re.I):
            raise ValueError('Decoder in payload: ' + p.name)
        if p.is_file() and legal not in p.parents and destination not in p.parents and '_CodeSignature' not in p.parts:
            rel = p.relative_to(base).as_posix()
            components[rel] = dict(type='file', name=rel, hashes=[{'alg': 'SHA-256', 'content': digest(p)}])
    sbom = dict(bomFormat='CycloneDX', specVersion='1.5', version=1,
                metadata=dict(component=dict(type='application', name='WirePulse-' + rid,
                              version=(root.parent / 'VERSION').read_text().strip())),
                components=list(components.values()))
    (legal / 'sbom.cdx.json').write_text(json.dumps(sbom, indent=2), encoding='utf8')


if __name__ == '__main__':
    collect(Path(__file__).resolve().parents[1], Path(sys.argv[1]) / 'ThirdPartyNotices', 'osx-arm64')
