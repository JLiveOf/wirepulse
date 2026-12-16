from pathlib import Path
import subprocess

app = defines["app"]
project_dir = Path(defines["project"])
format = "UDZO"
files = [app]
symlinks = {"Applications": "/Applications"}
icon = str(project_dir / "Resources" / "WirePulse.icns")
window_rect = ((160, 140), (760, 460))
icon_size = 140
text_size = 15
icon_locations = {"WirePulse.app": (230, 221), "Applications": (530, 221)}
packaging = project_dir / "packaging"
label_background = Path(defines["layout_assets"])
subprocess.run(
    ["xcrun", "swift", str(packaging / "FinderLabelBacking.swift"),
     str(packaging / "FinderBackground.png"), str(label_background),
     *(str(x) for x, _ in icon_locations.values()), str(icon_locations["WirePulse.app"][1] + 91)],
    check=True,
)
background = str(label_background / "FinderBackground.png")
show_status_bar = False
show_toolbar = False
show_path_bar = False
show_sidebar = False
