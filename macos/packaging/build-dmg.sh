#!/bin/zsh
set -euo pipefail

project_dir=${0:A:h:h}
app=${1:-"$project_dir/dist/WirePulse.app"}
output_dir=${2:-"$project_dir/dist"}
python_bin=${WIREPULSE_DMG_PYTHON:-python3}
"$python_bin" -c "import dmgbuild" || { print -u2 "Install dmgbuild==1.6.5 to package the Finder layout."; exit 1; }
[[ -x "$app/Contents/MacOS/WirePulse" ]] || { print -u2 "Build WirePulse.app before packaging."; exit 1; }

architecture=$(xcrun lipo -archs "$app/Contents/MacOS/WirePulse")
case "$architecture" in
  arm64|x86_64) ;;
  *) print -u2 "Expected a single ARM64 or Intel architecture, received $architecture."; exit 1 ;;
esac
version=$(tr -d '[:space:]' < "$project_dir/../VERSION")
[[ "$version" =~ '^[0-9]+\.[0-9]+\.[0-9]+(-[A-Za-z0-9.]+)?$' ]] || { print -u2 "Invalid WirePulse version."; exit 1; }
mkdir -p "$output_dir"
output="$output_dir/WirePulse-$version-macOS-$architecture.dmg"
[[ ! -e "$output" ]] || { print -u2 "The disk image already exists: $output"; exit 1; }

codesign --verify --deep --strict "$app"
"$python_bin" -m dmgbuild -s "$project_dir/packaging/FinderLayout.py" -D "app=${app:A}" -D "project=$project_dir" "WirePulse Hibiki" "$output"
codesign --force --sign - "$output"
codesign --verify --strict "$output"
hdiutil verify "$output"
mount_dir=$(mktemp -d)
trap 'hdiutil detach "$mount_dir" >/dev/null || true; rmdir "$mount_dir"' EXIT
hdiutil attach -readonly -nobrowse -noautoopen -mountpoint "$mount_dir" "$output" >/dev/null
codesign --verify --deep --strict "$mount_dir/WirePulse.app"
cmp "$mount_dir/.background.tiff" "$project_dir/packaging/HibikiBackground.tiff"
cmp "$mount_dir/.VolumeIcon.icns" "$project_dir/Resources/WirePulse.icns"
"$python_bin" "$project_dir/packaging/check-layout.py" "$mount_dir"
shasum -a 256 "$output"
