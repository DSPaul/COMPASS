#!/usr/bin/env bash
# Builds COMPASS.app for one macOS architecture and packs it as a .dmg (first installs) and a zip (in-app updates).
# Must run on macOS (sips, iconutil, codesign, hdiutil, ditto).
#
# Usage: Deployment/macos/package.sh <osx-arm64|osx-x64> [output-dir]
#
# The app is ad-hoc signed, as there is no Apple Developer ID yet. Apple Silicon refuses to run unsigned code,
# ad-hoc signing is enough for that, but Gatekeeper still warns users on first launch.
# TODO: sign with a Developer ID (hardened runtime + entitlements) and notarize once there is an Apple Developer account.
set -euo pipefail

RID="${1:?Usage: package.sh <osx-arm64|osx-x64> [output-dir]}"
REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUTPUT_DIR="${2:-$REPO_ROOT/Deployment/Versions}"

case "$RID" in
  osx-arm64) ARCH_NAME="AppleSilicon" ;;
  osx-x64)   ARCH_NAME="Intel" ;;
  *) echo "Unsupported runtime identifier: $RID" >&2; exit 1 ;;
esac

VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$REPO_ROOT/Directory.Build.props" | head -n 1)"
WORK_DIR="$(mktemp -d)"
trap 'rm -rf "$WORK_DIR"' EXIT

APP_BUNDLE="$WORK_DIR/COMPASS.app"
DMG_PATH="$OUTPUT_DIR/$VERSION/COMPASS_${VERSION}_macOS_${ARCH_NAME}.dmg"
# Used by the in-app updater, which picks it by the _update.zip suffix and the architecture name
UPDATE_ZIP_PATH="$OUTPUT_DIR/$VERSION/COMPASS_${VERSION}_macOS_${ARCH_NAME}_update.zip"

echo "Packaging COMPASS $VERSION for $RID"

dotnet publish "$REPO_ROOT/Source/COMPASS.macOS/COMPASS.macOS.csproj" \
  --configuration Release \
  --runtime "$RID" \
  --self-contained true \
  -p:UseAppHost=true \
  -o "$APP_BUNDLE/Contents/MacOS"

mkdir -p "$APP_BUNDLE/Contents/Resources"
sed "s/{{VERSION}}/$VERSION/g" "$REPO_ROOT/Deployment/macos/Info.plist" > "$APP_BUNDLE/Contents/Info.plist"

# Build the .icns from the 512px PNG icon
ICONSET="$WORK_DIR/COMPASS.iconset"
ICON_SOURCE="$REPO_ROOT/Source/COMPASS.Common/Assets/COMPASS_Icon-512x512.png"
mkdir -p "$ICONSET"
for SIZE in 16 32 128 256 512; do
  sips -z "$SIZE" "$SIZE" "$ICON_SOURCE" --out "$ICONSET/icon_${SIZE}x${SIZE}.png" > /dev/null
  DOUBLE_SIZE=$((SIZE * 2))
  if [ "$DOUBLE_SIZE" -le 512 ]; then
    sips -z "$DOUBLE_SIZE" "$DOUBLE_SIZE" "$ICON_SOURCE" --out "$ICONSET/icon_${SIZE}x${SIZE}@2x.png" > /dev/null
  fi
done
iconutil -c icns "$ICONSET" -o "$APP_BUNDLE/Contents/Resources/COMPASS.icns"

# Ad-hoc sign every file in Contents/MacOS first (codesign treats them all as code, .dll files included),
# then the bundle itself (Apple advises against --deep)
find "$APP_BUNDLE/Contents/MacOS" -type f ! -path "$APP_BUNDLE/Contents/MacOS/COMPASS" | while read -r BUNDLE_FILE; do
  codesign --force --sign - "$BUNDLE_FILE" 2> /dev/null
done
codesign --force --sign - "$APP_BUNDLE"
codesign --verify --verbose "$APP_BUNDLE"

# Disk image with a link to /Applications so users can drag the app in
DMG_STAGING="$WORK_DIR/dmg"
mkdir -p "$DMG_STAGING" "$(dirname "$DMG_PATH")"
cp -R "$APP_BUNDLE" "$DMG_STAGING/"
ln -s /Applications "$DMG_STAGING/Applications"
rm -f "$DMG_PATH"
hdiutil create -volname "COMPASS $VERSION" -srcfolder "$DMG_STAGING" -ov -format UDZO "$DMG_PATH"

# ditto keeps the extended attributes that hold the signatures of the non Mach-O files (.dll etc.)
rm -f "$UPDATE_ZIP_PATH"
ditto -c -k --keepParent "$APP_BUNDLE" "$UPDATE_ZIP_PATH"

echo "Created $DMG_PATH"
echo "Created $UPDATE_ZIP_PATH"
