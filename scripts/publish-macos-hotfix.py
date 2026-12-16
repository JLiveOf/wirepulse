import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile


def gh(*args):
    return subprocess.check_output(["gh", *args], text=True)


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def describe(path):
    return {"size": path.stat().st_size, "sha256": digest(path)}


def verify_signature(folder):
    subprocess.run(["openssl", "dgst", "-sha256", "-verify", "desktop/Assets/update-root.pem",
                    "-signature", str(folder / "UPDATE-MANIFEST.sig"),
                    str(folder / "UPDATE-MANIFEST.json")], check=True)


repo = os.environ["GITHUB_REPOSITORY"]
approved_build = sys.argv[2] if len(sys.argv) > 2 else None
dmg_only = sys.argv[3:] == ["--dmg-only"]
assert len(sys.argv) <= 3 or dmg_only
commit = approved_build or os.environ["GITHUB_SHA"]
base = f"repos/{repo}/releases"
version = Path("VERSION").read_text().strip()
tag = f"v{version}"
folder = Path(sys.argv[1])
release = json.loads(gh("api", f"{base}/tags/{tag}"))
assert not release["draft"] and not release["prerelease"]
old = {asset["name"]: asset for asset in release["assets"]}
zip_name = f"WirePulse-{version}-macOS-arm64.zip"
dmg_name = f"WirePulse-{version}-macOS-arm64.dmg"
identity_name = "BUILD-INFO.json"
checksums_name = "SHA256SUMS.txt"
names = [dmg_name, checksums_name] if dmg_only else [zip_name, dmg_name, identity_name, checksums_name]
signed_names = ["UPDATE-MANIFEST.json", "UPDATE-MANIFEST.sig"]
assert all(name in old for name in signed_names) or not any(name in old for name in signed_names)
signed = all(name in old for name in signed_names)
assert signed or not (approved_build or dmg_only), "The approved hotfix requires a signed stable base"
metadata = [identity_name, checksums_name] + (signed_names if signed else [])
gh("release", "download", tag, "--repo", repo, "--dir", str(folder),
   *(argument for name in metadata for argument in ("--pattern", name)))
for name in metadata:
    assert old[name]["digest"] == "sha256:" + digest(folder / name)
if signed:
    verify_signature(folder)
    signed_manifest = json.loads((folder / signed_names[0]).read_text())
    assert signed_manifest["schema"] == 1 and signed_manifest["tag"] == tag
    assert set(signed_manifest["assets"]) == set(old) - set(signed_names)
    for name, entry in signed_manifest["assets"].items():
        assert old[name]["digest"] == "sha256:" + entry["sha256"]
        assert old[name]["size"] == entry["size"]
builds = json.loads((folder / identity_name).read_text())
if dmg_only:
    assert builds["macos"]["id"] == commit and builds["macos"]["version"] == version
else:
    with zipfile.ZipFile(folder / zip_name) as archive:
        assert archive.testzip() is None
        build = json.loads(archive.read("WirePulse.app/Contents/Resources/build-info.json"))
    assert build["id"] == commit and build["version"] == version
    assert build["sequence"] > builds["macos"]["sequence"]
    builds["macos"] = build
    (folder / identity_name).write_text(json.dumps(builds, indent=2) + "\n")
manifest = folder / checksums_name
lines = []
for line in manifest.read_text().splitlines():
    previous, name = line.split(maxsplit=1)
    name = name.lstrip("*")
    assert old[name]["digest"] == "sha256:" + previous
    lines.append(f"{digest(folder / name) if name in names else previous}  {name}")
manifest.write_text("\n".join(lines) + "\n")

if signed:
    signing_key = os.environ.pop("WIREPULSE_UPDATE_SIGNING_KEY_PEM", "").strip()
    assert signing_key, "The stable update signing key is required"
    signed_manifest["assets"].update({name: describe(folder / name) for name in names})
    manifest_path, signature_path = (folder / name for name in signed_names)
    manifest_path.write_bytes((json.dumps(signed_manifest, separators=(",", ":"), sort_keys=True) + "\n").encode())
    with tempfile.TemporaryDirectory() as working:
        key = Path(working) / "key.pem"
        fd = os.open(key, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600)
        with os.fdopen(fd, "w", encoding="ascii") as output:
            output.write(signing_key + "\n")
        subprocess.run(["openssl", "dgst", "-sha256", "-sign", str(key),
                        "-out", str(signature_path), str(manifest_path)], check=True)
    verify_signature(folder)
    names += signed_names

description = (
    "Syphon now publishes video in the correct orientation. The macOS DMG has the new Finder design. "
    "The macOS DMG, updater ZIP and signed release metadata were updated in place."
    if approved_build else
    "The music card now shows **AirPlay audio** when the Mac receives active AirPlay audio "
    "and the source is set to Automatic. Only macOS downloads were updated."
)
notes = release["body"] + f"\n\n### macOS hotfix\n\n{description}\n\nHotfix source: https://github.com/{repo}/commit/{commit}\n"
if dmg_only:
    notes = release["body"].rstrip() + "\n\nThe macOS DMG now gives the native Finder labels a light backing for better contrast.\n"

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
    gh("api", "--method", "PATCH", f"{base}/{release['id']}", "-f", f"body={notes}")
except Exception:
    for asset in staged.values():
        gh("api", "--method", "DELETE", f"{base}/assets/{asset['id']}")
    for name in backups:
        gh("api", "--method", "PATCH", f"{base}/assets/{old[name]['id']}", "-f", f"name={name}")
    raise

for name in backups:
    gh("api", "--method", "DELETE", f"{base}/assets/{old[name]['id']}")
print("Verified macOS replacements and preserved all non-macOS downloads.")
