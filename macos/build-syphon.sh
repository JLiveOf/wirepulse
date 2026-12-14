#!/bin/zsh
set -euo pipefail

root="${1:?Provide a local build directory}"
revision=f4761677a45b8034a3c2069ec0f3d2553da81fba
mkdir -p "$root"
root=${root:A}
source="$root/source"
if [[ ! -d "$source/.git" ]]; then
    git init -q "$source"
fi
git -C "$source" fetch --depth 1 https://github.com/Syphon/Syphon-Framework.git "$revision"
git -C "$source" checkout --detach "$revision"
xcodebuild -project "$source/Syphon.xcodeproj" -scheme Syphon -configuration Release \
    -derivedDataPath "$root/build" ARCHS=arm64 ONLY_ACTIVE_ARCH=YES CODE_SIGNING_ALLOWED=NO \
    MACOSX_DEPLOYMENT_TARGET=14.2 build
cp "$source/License.txt" "$root/build/Build/Products/Release/"
