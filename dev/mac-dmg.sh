#!/bin/bash
# Wraps the signed Catalyst app in a DMG, signs it, notarizes it and staples the ticket.
#
#   CHRISTMAS_SIGN_ID="Developer ID Application: <NAME> (<TEAM>)" \
#   CHRISTMAS_NOTARY_PROFILE=notary dev/mac-dmg.sh [out/mac-catalyst/Christmas 2026.app]
#
# No secrets here: both the identity and the notarytool keychain profile come from variables.
set -euo pipefail
cd "$(dirname "$0")/.."

APP="${1:-out/mac-catalyst/Christmas 2026.app}"
NAME=christmas2026-10-mac.dmg
STAGE=out/dmg-stage
ID="${CHRISTMAS_SIGN_ID:?set CHRISTMAS_SIGN_ID}"
PROFILE="${CHRISTMAS_NOTARY_PROFILE:-notary}"

rm -rf "$STAGE" "$NAME"; mkdir -p "$STAGE"
ditto "$APP" "$STAGE/$(basename "$APP")"
ln -s /Applications "$STAGE/Applications"

hdiutil create -volname "Christmas 2026" -srcfolder "$STAGE" -ov -format UDZO "$NAME"
codesign --force --timestamp --sign "$ID" "$NAME"

xcrun notarytool submit "$NAME" --keychain-profile "$PROFILE" --wait
xcrun stapler staple "$NAME"
xcrun stapler validate "$NAME"
spctl -a -t open --context context:primary-signature -v "$NAME"
shasum -a 256 "$NAME"
