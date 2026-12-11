#!/usr/bin/env python3
"""Sign the validated release set with the private key held outside the repository."""
import hashlib
import json
import os
import pathlib
import subprocess
import sys
import tempfile

root = pathlib.Path(__file__).resolve().parents[1]
folder = pathlib.Path(sys.argv[1])
tag = sys.argv[2]
version = (root / "VERSION").read_text().strip()
public = root / "desktop/Assets/update-root.pem"
key = os.environ.pop("WIREPULSE_UPDATE_SIGNING_KEY_PEM", "").strip()
if tag != "v" + version or "-" in version:
    raise SystemExit("Signing requires the exact stable VERSION tag.")
if not public.is_file() or not key:
    raise SystemExit("Configure the committed public update-root.pem and WIREPULSE_UPDATE_SIGNING_KEY_PEM.")

assets = {}
for path in sorted(folder.iterdir()):
    if path.is_file() and path.name not in {"UPDATE-MANIFEST.json", "UPDATE-MANIFEST.sig"}:
        with path.open("rb") as stream:
            assets[path.name] = {"size": path.stat().st_size, "sha256": hashlib.file_digest(stream, "sha256").hexdigest()}

manifest = folder / "UPDATE-MANIFEST.json"
signature = folder / "UPDATE-MANIFEST.sig"
identity = json.loads((folder / "BUILD-INFO.json").read_text(encoding="utf-8"))
commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip()
if not identity or any(item["id"] != commit for item in identity.values()):
    raise SystemExit("Platform identities must all match the tagged commit.")
manifest.write_bytes((json.dumps({"schema": 1, "tag": tag, "commit": commit, "assets": assets},
                                 separators=(",", ":"), sort_keys=True) + "\n").encode())
with tempfile.TemporaryDirectory() as working:
    private = pathlib.Path(working) / "key.pem"
    fd = os.open(private, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600)
    with os.fdopen(fd, "w", encoding="ascii") as output:
        output.write(key + "\n")
    subprocess.run(["openssl", "dgst", "-sha256", "-sign", str(private), "-out", str(signature), str(manifest)], check=True)
subprocess.run(["openssl", "dgst", "-sha256", "-verify", str(public),
                "-signature", str(signature), str(manifest)], check=True)
