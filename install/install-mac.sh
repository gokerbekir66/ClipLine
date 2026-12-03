#!/bin/bash
# ClipLine (by GKR Studio) one-line installer for macOS:
#   curl -fsSL https://github.com/gokerbekir66/ClipLine/releases/latest/download/install-mac.sh | bash
set -e
URL="https://github.com/gokerbekir66/ClipLine/releases/latest/download/ClipLine-macos.zip"
TMP="$(mktemp -d)"
echo "Downloading ClipLine ..."
curl -fL --progress-bar "$URL" -o "$TMP/ClipLine.zip"
ditto -x -k "$TMP/ClipLine.zip" "$TMP/x"
# ad-hoc sign and clear the quarantine flag before moving it into /Applications
xattr -cr "$TMP/x/ClipLine.app" 2>/dev/null || true
codesign --force --deep --sign - "$TMP/x/ClipLine.app" >/dev/null 2>&1 || true
APP="/Applications/ClipLine.app"
pkill -x ClipLine 2>/dev/null || true
rm -rf "$APP"
mv "$TMP/x/ClipLine.app" /Applications/
rm -rf "$TMP"
open "$APP"
echo "ClipLine is installed in Applications."
