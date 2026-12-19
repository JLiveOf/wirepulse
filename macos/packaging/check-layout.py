"""Validate a freshly mounted, read-only Hibiki image."""
import os
import sys
from pathlib import Path
from ds_store import DSStore

root = Path(sys.argv[1])
if os.readlink(root / "Applications") != "/Applications":
    raise ValueError("Invalid Applications link")
with DSStore.open(str(Path(__file__).with_name("FinderLayout.DS_Store")), "r") as ref, DSStore.open(str(root / ".DS_Store"), "r") as disk:
    for name in ("WirePulse.app", "Applications"):
        if disk[name]["Iloc"] != ref[name]["Iloc"]:
            raise ValueError(name)
    view = disk["."]["icvp"]
    for key in ("iconSize", "textSize", "backgroundType", "arrangeBy"):
        if view[key] != ref["."]["icvp"][key]:
            raise ValueError(key)
    if not view.get("backgroundImageAlias") or ".background.tiff" not in str(disk["."]["pBBk"]):
        raise ValueError("Missing Finder background reference")
    print("Hibiki Finder layout verified")
