#!/bin/bash
# Builds ClipLine.app (universal arm64 + x86_64) from the Swift sources — no Xcode project needed,
# only the Command Line Tools (xcode-select --install).
#
#   ./build.sh          build build/ClipLine.app
#   ./build.sh --run    build and launch
#   ./build.sh --install  build and copy to /Applications
set -euo pipefail
cd "$(dirname "$0")"

APP="build/ClipLine.app"
MIN_OS="13.0"
SOURCES=(Sources/*.swift)
FLAGS=(-O -swift-version 5 -framework AppKit -framework SwiftUI -framework ServiceManagement -framework CryptoKit)

echo "▸ Cleaning"
rm -rf build
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" build/obj

echo "▸ Compiling (arm64)"
swiftc "${FLAGS[@]}" -target "arm64-apple-macos$MIN_OS" "${SOURCES[@]}" -o build/obj/ClipLine-arm64
echo "▸ Compiling (x86_64)"
if swiftc "${FLAGS[@]}" -target "x86_64-apple-macos$MIN_OS" "${SOURCES[@]}" -o build/obj/ClipLine-x86_64 2>/dev/null; then
    lipo -create build/obj/ClipLine-arm64 build/obj/ClipLine-x86_64 -output "$APP/Contents/MacOS/ClipLine"
else
    echo "  (x86_64 slice skipped — building arm64 only)"
    cp build/obj/ClipLine-arm64 "$APP/Contents/MacOS/ClipLine"
fi

echo "▸ Bundle"
cp Info.plist "$APP/Contents/Info.plist"
# CI passes VERSION (from the git tag) so the app knows its own version for in-app updates
if [ -n "${VERSION:-}" ]; then
    /usr/libexec/PlistBuddy -c "Set :CFBundleShortVersionString $VERSION" "$APP/Contents/Info.plist"
    /usr/libexec/PlistBuddy -c "Set :CFBundleVersion $VERSION" "$APP/Contents/Info.plist"
fi

if [[ -f Resources/AppIcon-1024.png ]]; then
    echo "▸ App icon"
    ICONSET=build/obj/AppIcon.iconset
    mkdir -p "$ICONSET"
    for s in 16 32 128 256 512; do
        sips -z $s $s Resources/AppIcon-1024.png --out "$ICONSET/icon_${s}x${s}.png" >/dev/null
        sips -z $((s*2)) $((s*2)) Resources/AppIcon-1024.png --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
    done
    iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/AppIcon.icns"
fi

echo "▸ Ad-hoc signing"
codesign --force --deep --sign - "$APP" >/dev/null

echo "✓ Built $APP"

case "${1:-}" in
    --run)
        pkill -x ClipLine 2>/dev/null || true
        open "$APP"
        ;;
    --install)
        pkill -x ClipLine 2>/dev/null || true
        rm -rf /Applications/ClipLine.app
        cp -R "$APP" /Applications/
        echo "✓ Installed to /Applications/ClipLine.app"
        open /Applications/ClipLine.app
        ;;
esac
