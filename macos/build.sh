#!/bin/zsh
set -euo pipefail
project_dir=${0:A:h}
app_dir="${WIREPULSE_OUTPUT_DIR:-$project_dir/dist}/WirePulse.app"
mkdir -p "$app_dir/Contents/MacOS" "$app_dir/Contents/Resources"
extension_dir="$app_dir/Contents/PlugIns/WirePulseFinder.appex"
mkdir -p "$extension_dir/Contents/MacOS"
python3 "$project_dir/../scripts/build-info.py" "$app_dir/Contents/Resources/build-info.json"
cp "$project_dir/Resources/Info.plist" "$app_dir/Contents/Info.plist"
cp -R "$project_dir/Resources/en.lproj" "$project_dir/Resources/es.lproj" "$app_dir/Contents/Resources/"
python3 "$project_dir/../scripts/pack-spatial.py" "$app_dir/Contents/Resources/Spatial"
xcrun clang++ -arch arm64 -mmacosx-version-min=14.2 -std=c++17 -O3 -c "$project_dir/../native/Spatial.cpp" -o "$app_dir/../Spatial.o"
cp "$project_dir/../desktop/Assets/en.json" "$app_dir/Contents/Resources/en.json"
cp "$project_dir/../desktop/Assets/supporters.json" "$project_dir"/../desktop/Assets/support-*.png "$app_dir/Contents/Resources/"
if [[ -f "$project_dir/../desktop/Assets/update-root.pem" ]]; then
 cp "$project_dir/../desktop/Assets/update-root.pem" "$app_dir/Contents/Resources/update-root.pem"
else
 rm -f "$app_dir/Contents/Resources/update-root.pem"
fi
cp "$project_dir/../desktop/Assets"/neko-*.png "$app_dir/Contents/Resources/"
cp "$project_dir/../desktop/Assets/default-scene.json" "$app_dir/Contents/Resources/default-scene.json"
cp "$project_dir"/../desktop/Assets/tutorial-mac-*.png "$project_dir"/../desktop/Assets/onboarding-*.png "$app_dir/Contents/Resources/"
cp "$project_dir/../desktop/Assets/Shutdown.wav" "$app_dir/Contents/Resources/Shutdown.wav"
cp "$project_dir/../desktop/Assets/Setup-"*.wav "$app_dir/Contents/Resources/"
cp "$project_dir/../desktop/Assets/whats-new.json" "$project_dir/../desktop/Assets/whats-new-history.json" "$app_dir/Contents/Resources/"
cp "$project_dir/../desktop/Assets/Welcome.wav" "$app_dir/Contents/Resources/Welcome.wav"
cp "$project_dir/Resources/WirePulse.icns" "$app_dir/Contents/Resources/WirePulse.icns"
syphon_flags=()
if [[ -n "${WIREPULSE_SYPHON_SDK:-}" ]]; then
 frameworks="$app_dir/Contents/Frameworks"
 mkdir -p "$frameworks"
 ditto "$WIREPULSE_SYPHON_SDK/Syphon.framework" "$frameworks/Syphon.framework"
 /usr/bin/codesign --force --sign - "$frameworks/Syphon.framework"
 test -f "$frameworks/Syphon.framework/Headers/SyphonMetalServer.h"
 syphon_flags=(-D WIREPULSE_SYPHON -F "$frameworks" -framework Syphon -Xlinker -rpath -Xlinker @loader_path/../Frameworks)
fi
xcrun swiftc "${WIREPULSE_SWIFT_OPT:--O}" -swift-version 5 -target arm64-apple-macos14.2 \
 "$project_dir"/Sources/*.swift "$app_dir/../Spatial.o" -lc++ \
 -framework AppKit -framework SwiftUI -framework MetalKit -framework CoreAudio -framework Accelerate -framework ServiceManagement -framework WebKit -framework AVFoundation \
 "${syphon_flags[@]}" -framework ScreenCaptureKit -o "$app_dir/Contents/MacOS/WirePulse"
/usr/bin/sed "s/@VERSION@/$(cat "$project_dir/../VERSION")/g" "$project_dir/FinderExtension/Info.plist" > "$extension_dir/Contents/Info.plist"
xcrun swiftc "${WIREPULSE_SWIFT_OPT:--O}" -swift-version 5 -target arm64-apple-macos14.2 \
 -module-name WirePulseFinder -emit-library -Xlinker -bundle \
 "$project_dir/FinderExtension/FinderExtension.swift" -framework AppKit -framework FinderSync \
 -o "$extension_dir/Contents/MacOS/WirePulseFinder"
/usr/bin/codesign --force --sign - --identifier dev.wirepulse.macos.finder "$extension_dir"
python3 "$project_dir/../desktop/packaging/notices.py" "$app_dir/Contents/Resources"
if [[ -n "${WIREPULSE_SYPHON_SDK:-}" ]]; then
 mkdir -p "$app_dir/Contents/Resources/ThirdPartyNotices/Syphon"
 cp "$WIREPULSE_SYPHON_SDK/License.txt" "$app_dir/Contents/Resources/ThirdPartyNotices/Syphon/"
fi
/usr/bin/codesign --force --sign - --identifier dev.wirepulse.macos "$app_dir"
