#!/bin/bash
# Builds OpenTK head as macOS app bundle. Run on a Mac from any folder.
# Usage: dev/mac-opentk-app.sh [osx-arm64|osx-x64]   (default: this Mac's processor)
# Result: out/mac-opentk/<rid>/Christmas 2026 - OpenTK.app, unsigned.
# Sign: codesign --force --deep --options runtime --entitlements OpenTk/macos/entitlements.plist --sign "<identity>" "<app>"
set -euo pipefail
cd "$(dirname "$0")/.."

if [ "$(uname -m)" = "arm64" ]; then HOST=osx-arm64; else HOST=osx-x64; fi

RID="${1:-$HOST}"
OUT="out/mac-opentk/$RID"
APP="$OUT/Christmas 2026 - OpenTK.app"

rm -rf "$OUT"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
dotnet publish OpenTk/ChristmasOpenTk.csproj -c Release -r "$RID" --self-contained -o "$APP/Contents/MacOS"
cp OpenTk/macos/Info.plist "$APP/Contents/Info.plist"
cp OpenTk/macos/appicon.icns "$APP/Contents/Resources/appicon.icns"
chmod +x "$APP/Contents/MacOS/ChristmasOpenTk"
echo "$APP"
