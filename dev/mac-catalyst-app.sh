#!/bin/bash
# Builds the Mac Catalyst app as a UNIVERSAL (arm64 + x86_64) Release bundle and signs it for
# distribution outside the App Store. Run on a Mac from any folder.
#
#   dev/mac-catalyst-app.sh                      # build only, left ad-hoc signed
#   CHRISTMAS_SIGN_ID="Developer ID Application: <NAME> (<TEAMID>)" dev/mac-catalyst-app.sh
#
# Result: out/mac-catalyst/Christmas 2026.app
#
# Notarization is deliberately NOT done here. After this script:
#   xcrun notarytool submit <zip-or-dmg> --keychain-profile <profile> --wait
#   xcrun stapler staple <zip-or-dmg>
# Until that is done `spctl -a -vv` says "rejected, source=Unnotarized Developer ID", which is
# the expected state for a correctly signed but un-notarized build.
set -euo pipefail
cd "$(dirname "$0")/.."

PROJ=Maui/ChristmasMaui.csproj
TFM=net11.0-maccatalyst
OUT=out/mac-catalyst
APP="$OUT/Christmas 2026.app"
ENTITLEMENTS=Maui/macos/entitlements.plist

# A RID list on the command line does not work with this SDK:
#   -p:RuntimeIdentifiers=a;b  -> MSB1006 (unescaped) or NETSDK1083 (escaped as %3B).
# So each architecture is built on its own and the two bundles are merged below.
for RID in maccatalyst-arm64 maccatalyst-x64; do
    echo "=== $RID"
    dotnet build "$PROJ" -c Release -f "$TFM" \
        -p:TargetFrameworks="$TFM" -p:RuntimeIdentifier="$RID"
done

ARM="Maui/bin/Release/$TFM/maccatalyst-arm64/Christmas 2026.app"
X64="Maui/bin/Release/$TFM/maccatalyst-x64/Christmas 2026.app"

rm -rf "$OUT"; mkdir -p "$OUT"
ditto "$ARM" "$APP"

# Merge every Mach-O that exists in both bundles: the main binary, the MonoBundle dylibs
# (libcoreclr, libSystem.*, ChristmasMaui.r2r.dylib) and the two framework binaries.
merged=0
while IFS= read -r f; do
    rel="${f#$APP/}"
    if [ -f "$X64/$rel" ] && file "$f" | grep -q 'Mach-O'; then
        lipo -create "$f" "$X64/$rel" -output "$f.uni" && mv "$f.uni" "$f"
        merged=$((merged + 1))
    fi
done < <(find "$APP" -type f)
echo "merged $merged Mach-O files"
lipo -info "$APP/Contents/MacOS/ChristmasMaui"

ID="${CHRISTMAS_SIGN_ID:-}"
if [ -z "$ID" ]; then
    echo "CHRISTMAS_SIGN_ID not set: leaving the bundle ad-hoc signed, not distributable."
    exit 0
fi

# Sign inside out: nested code first, the bundle last. --options runtime turns on the hardened
# runtime, --timestamp embeds Apple's trusted timestamp so the build keeps launching after the
# certificate expires.
while IFS= read -r fw; do
    codesign --force --timestamp --options runtime --sign "$ID" "$fw"
done < <(find "$APP/Contents/Frameworks" -maxdepth 1 -name '*.framework')

while IFS= read -r dylib; do
    codesign --force --timestamp --options runtime --sign "$ID" "$dylib"
done < <(find "$APP/Contents/MonoBundle" -name '*.dylib')

codesign --force --timestamp --options runtime --entitlements "$ENTITLEMENTS" --sign "$ID" "$APP"

echo "=== verify"
codesign -dv --verbose=4 "$APP" 2>&1 | grep -E 'Format|CodeDirectory|Authority|Timestamp|TeamIdentifier|Runtime'
codesign --verify --deep --strict "$APP" && echo "signature valid"
spctl -a -vv "$APP" || true
