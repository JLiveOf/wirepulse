"""Offline release checks. No telemetry, production access or extraction."""
import csv, hashlib, json, os, pathlib, re, stat, subprocess, sys, tarfile, zipfile

root = pathlib.Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / 'desktop/packaging'))
from notices import DOCS, digest

errors, warnings = [], []
with (root/'docs/legal/assets.csv').open(encoding='utf8') as f:
    inventory = {r['path']: r for r in csv.DictReader(f)}
paths = subprocess.check_output(['git', 'ls-files', '-z'], cwd=root).decode().split('\0')
for path in filter(None, paths):
    file = root/path
    if not file.is_file():
        continue
    if re.search(r'\.(wav|aiff?|flac|mp[34]|ico|icns|gif|web[mp]|png|jpe?g|bmp|ttf|woff2?|otf|svg|mov|ogg|m4a|mkv|avi|avif|heic)$', path, re.I):
        if inventory.get(path, {}).get('sha256') != digest(file):
            errors.append('unreviewed media ' + path)
    if re.search(r'(\.env|\.pfx|\.p12|\.key|\.keychain|id_rsa|\.dev\.vars)$', path, re.I):
        errors.append('sensitive filename ' + path)
    if file.stat().st_size < 4000000 and re.search(
            rb'-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----|gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{70,}',
            file.read_bytes()):
        errors.append('possible credential in ' + path)
for path in inventory:
    if path not in paths:
        errors.append('missing asset ' + path)
warnings.append('Review third-party rights, samples, SDK terms and installer permissions manually')


def doc_digest(path):
    return hashlib.sha256(path.read_bytes().replace(b'\r\n', b'\n')).hexdigest()


def verify(files):
    roots = [n[:-len('Legal/PRIVACY.md')] for n in files if n.endswith('/Legal/PRIVACY.md')]
    if len(roots) != 1:
        errors.append('missing or ambiguous legal root')
        return
    base = roots[0]
    for doc in DOCS:
        if files.get(base+'Legal/'+doc) != doc_digest(root/doc):
            errors.append('missing or different ' + doc)
    if files.get(base+'Legal/assets.csv') != doc_digest(root/'docs/legal/assets.csv'):
        errors.append('asset inventory mismatch')
    for path in inventory:
        if path.endswith('.wav') and not any(k in (base+path[8:], base+path.split('/')[-1]) and
                                              v == inventory[path]['sha256'] for k, v in files.items()):
            errors.append('audio mismatch ' + path)
    if any(re.search(r'/(VideoDecoder/|ff(mpeg|probe|play)(\.exe)?$)', n, re.I) for n in files):
        errors.append('bundled decoder')
    if base.endswith('Contents/Resources/'):
        base = base[:-len('Resources/')]
        # Bundle signing rewrites the Mach-O. Require a separate post-signing record.
        record = os.environ.get('WIREPULSE_MACOS_SIGNED_SBOM', 'docs/legal/osx-arm64/signed.cdx.json')
        signed = json.loads((root / record).read_bytes())
        expected = next(c['hashes'][0]['content'] for c in signed['components'] if c['name']=='MacOS/WirePulse')
        binary = next(c for c in sbom['components'] if c['name']=='MacOS/WirePulse')
        binary['hashes'][0]['content'] = expected
    elif base+'ThirdPartyNotices/COMPONENTS.txt' not in files:
        errors.append('missing component notices')
    for c in sbom['components']:
        if c['type'] == 'file':
            if files.get(base+c['name']) != c['hashes'][0]['content']:
                errors.append('payload digest mismatch ' + c['name'])
        elif not c.get('licenses'):
            warnings.append('license review ' + c['name'])
    listed = {base+c['name'] for c in sbom['components'] if c['type']=='file'}
    for n in files:
        if n.startswith(base) and n not in listed and re.search(r'\.(dll|exe|so|msix|dylib)$', n, re.I):
            errors.append('unlisted binary ' + n)


for arg in sys.argv[1:]:
    files = {}
    sbom = None
    def add(name, stream):
        global sbom
        if name in files:
            errors.append('duplicate member ' + name)
        data = stream.read()
        if '/Legal/' in name and name.endswith(('.md', '.csv')):
            data = data.replace(b'\r\n', b'\n')
        files[name] = hashlib.sha256(data).hexdigest()
        if name.endswith('/Legal/sbom.cdx.json'):
            sbom = json.loads(data)
    if zipfile.is_zipfile(arg):
        with zipfile.ZipFile(arg) as archive:
            for entry in archive.infolist():
                if not entry.is_dir() and not entry.filename.startswith('__MACOSX/'):
                    add(entry.filename, archive.open(entry))
            framework = 'WirePulse.app/Contents/Frameworks/Syphon.framework/'
            alias = framework + 'Syphon'
            current = framework + 'Versions/Current'
            binary = framework + 'Versions/A/Syphon'
            if all(name in files for name in (alias, current, binary)):
                if (all(stat.S_ISLNK(archive.getinfo(name).external_attr >> 16) for name in (alias, current))
                        and archive.read(alias) == b'Versions/Current/Syphon'
                        and archive.read(current) == b'A'):
                    files[alias] = files[binary]
    else:
        with tarfile.open(arg) as archive:
            for entry in archive:
                if entry.isfile():
                    add(entry.name, archive.extractfile(entry))
    print(pathlib.Path(arg).name, len(files), 'files')
    if sbom:
        verify(files)
    else:
        errors.append('missing SBOM')
for item in sorted(set(warnings)):
    print('REVIEW', item)
for item in errors:
    print('ERROR', item)
sys.exit(bool(errors))
