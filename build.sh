#!/bin/bash
# Builds "Claude Switch.app" (universal: Apple Silicon + Intel) from src/
# and packages it with README.md into Claude-Switch.zip for sharing.
set -euo pipefail
cd "$(dirname "$0")"
APP="Claude Switch.app"

rm -rf "$APP" build Claude-Switch.zip
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" build
cp src/Info.plist "$APP/Contents/Info.plist"

# App icon (drawn by src/icon.swift)
mkdir -p build/AppIcon.iconset
xcrun swift src/icon.swift build/icon.png
for s in 16 32 128 256 512; do
  sips -z $s $s build/icon.png --out "build/AppIcon.iconset/icon_${s}x${s}.png" >/dev/null
  sips -z $((s*2)) $((s*2)) build/icon.png --out "build/AppIcon.iconset/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns build/AppIcon.iconset -o "$APP/Contents/Resources/AppIcon.icns"

# App binary
for arch in arm64 x86_64; do
  xcrun swiftc -O -swift-version 5 -parse-as-library \
    -target "$arch-apple-macos13.0" \
    src/ClaudeSwitch.swift -o "build/ClaudeSwitch-$arch"
done
lipo -create build/ClaudeSwitch-arm64 build/ClaudeSwitch-x86_64 -output "$APP/Contents/MacOS/ClaudeSwitch"
codesign --force --deep -s - "$APP"

# Shareable zip
mkdir -p build/pkg
cp -R "$APP" README.md build/pkg/
(cd build/pkg && ditto -c -k --sequesterRsrc . ../../Claude-Switch.zip)
rm -rf build
echo "Built: $APP and Claude-Switch.zip"
