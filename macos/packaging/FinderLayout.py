from pathlib import Path
from ds_store import DSStore

app = defines["app"]
project_dir = Path(defines["project"])
format = "UDZO"
files = [app]
symlinks = {"Applications": "/Applications"}
icon = str(project_dir / "Resources" / "WirePulse.icns")
packaging = project_dir / "packaging"
# Rebuild aliases on each new volume, copying only portable values.
with DSStore.open(str(packaging / "FinderLayout.DS_Store"), "r") as reference:
    view = reference["."]["icvp"]
    icon_locations = {name: reference[name]["Iloc"] for name in ("WirePulse.app", "Applications")}
    icon_size = view["iconSize"]
    text_size = view["textSize"]
# Match the TIFF canvas without the source Mac's sidebar and scroll offset.
window_rect = ((216, 343), (760, 460))
background = str(packaging / "HibikiBackground.tiff")
show_status_bar = False
show_toolbar = False
show_path_bar = False
show_sidebar = False
