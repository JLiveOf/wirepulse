from pathlib import Path

app = defines["app"]
project_dir = Path(__file__).resolve().parents[1]
format = "UDZO"
files = [app]
symlinks = {"Applications": "/Applications"}
icon = str(project_dir / "Resources" / "WirePulse.icns")
background = str(project_dir / "packaging" / "FinderBackground.png")
window_rect = ((160, 140), (760, 460))
icon_size = 140
text_size = 15
icon_locations = {"WirePulse.app": (230, 221), "Applications": (530, 221)}
show_status_bar = False
show_toolbar = False
show_path_bar = False
show_sidebar = False
