import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile


def gh(*args):
    return subprocess.check_output(["gh", *args], text=True)


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


repo = os.environ["GITHUB_REPOSITORY"]
commit = os.environ["GITHUB_SHA"]
base = f"repos/{repo}/releases"
version = Path("VERSION").read_text().strip()
tag = f"v{version}"
folder = Path(sys.argv[1])
release = json.loads(gh("api", f"{base}/tags/{tag}"))
assert not release["draft"] and not release["prerelease"]
old = {asset["name"]: asset for asset in release["assets"]}
zip_name = f"WirePulse-{version}-macOS-arm64.zip"
dmg_name = f"WirePulse-{version}-macOS-arm64.dmg"
names = [zip_name, dmg_name, "BUILD-INFO.json", "SHA256SUMS.txt"]
gh("release", "download", tag, "--repo", repo, "--dir", str(folder),
   "--pattern", "BUILD-INFO.json", "--pattern", "SHA256SUMS.txt")
for name in names[2:]:
    assert old[name]["digest"] == "sha256:" + digest(folder / name)
with zipfile.ZipFile(folder / zip_name) as archive:
    assert archive.testzip() is None
    build = json.loads(archive.read("WirePulse.app/Contents/Resources/build-info.json"))
assert build["id"] == commit and build["version"] == version
builds = json.loads((folder / "BUILD-INFO.json").read_text())
assert build["sequence"] > builds["macos"]["sequence"]
builds["macos"] = build
(folder / "BUILD-INFO.json").write_text(json.dumps(builds, indent=2) + "\n")
manifest = folder / "SHA256SUMS.txt"
lines = []
for line in manifest.read_text().splitlines():
    previous, name = line.split(maxsplit=1)
    name = name.lstrip("*")
    assert old[name]["digest"] == "sha256:" + previous
    lines.append(f"{digest(folder / name) if name in names else previous}  {name}")
manifest.write_text("\n".join(lines) + "\n")

# Stage each verified replacement before changing the public download names.
staged = {}
backups = []
try:
    for name in names:
        temporary = folder / f"pending-{commit[:8]}-{name}"
        (folder / name).rename(temporary)
        gh("release", "upload", tag, str(temporary), "--repo", repo)
        assets = json.loads(gh("api", f"{base}/{release['id']}/assets"))
        asset = next(a for a in assets if a["name"] == temporary.name)
        staged[name] = asset
        assert asset["digest"] == "sha256:" + digest(temporary)
    for name in names:
        gh("api", "--method", "PATCH", f"{base}/assets/{old[name]['id']}",
           "-f", f"name=backup-{commit[:8]}-{name}")
        backups.append(name)
        gh("api", "--method", "PATCH", f"{base}/assets/{staged[name]['id']}", "-f", f"name={name}")
    current = json.loads(gh("api", f"{base}/tags/{tag}"))
    assets = {asset["name"]: asset for asset in current["assets"]}
    assert all(assets[n]["id"] == staged[n]["id"] for n in names)
    assert all(assets[n]["id"] == a["id"] and assets[n]["digest"] == a["digest"]
               for n, a in old.items() if n not in names)
except Exception:
    for asset in staged.values():
        gh("api", "--method", "DELETE", f"{base}/assets/{asset['id']}")
    for name in backups:
        gh("api", "--method", "PATCH", f"{base}/assets/{old[name]['id']}", "-f", f"name={name}")
    raise

for name in backups:
    gh("api", "--method", "DELETE", f"{base}/assets/{old[name]['id']}")
notes = release["body"] + (
    "\n\n### macOS hotfix\n\n"
    "The music card now shows **AirPlay audio** when the Mac receives active AirPlay audio "
    "and the source is set to Automatic. Only macOS downloads were updated.\n\n"
    f"Hotfix source: https://github.com/{repo}/commit/{commit}\n"
)
gh("api", "--method", "PATCH", f"{base}/{release['id']}", "-f", f"body={notes}")
print("Verified macOS replacements and preserved all non-macOS downloads.")
