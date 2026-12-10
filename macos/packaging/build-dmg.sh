#!/bin/zsh
set -euo pipefail

project_dir=${0:A:h:h}
app=${1:-"$project_dir/dist/WirePulse.app"}
output_dir=${2:-"$project_dir/dist"}
command -v create-dmg >/dev/null || { print -u2 "Install create-dmg to package the Finder layout."; exit 1; }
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

stage=$(mktemp -d "${TMPDIR:-/tmp}/wirepulse-dmg.XXXXXXXX")
trap '[[ -d "$stage" ]] && rm -rf -- "$stage"' EXIT
ditto "$app" "$stage/WirePulse.app"
create-dmg --volname WirePulse --volicon "$project_dir/Resources/WirePulse.icns" \
  --background "$project_dir/packaging/FinderBackground.png" \
  --window-size 760 460 --icon-size 116 --text-size 14 \
  --icon WirePulse.app 230 220 --app-drop-link 530 220 \
  --format UDZO --filesystem HFS+ --no-internet-enable "$output" "$stage"
hdiutil verify "$output"
shasum -a 256 "$output"
