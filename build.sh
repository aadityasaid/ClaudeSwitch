#!/bin/bash
# Builds Claude Switch into dist/
#   ./build.sh          build everything
#   ./build.sh mac      dist/Claude Switch.app + dist/Claude-Switch-macOS.zip
#   ./build.sh windows  dist/ClaudeSwitchSetup.exe
#
# Needs (on a Mac): Xcode Command Line Tools; for Windows also Go, .NET SDK and NSIS (makensis).
set -euo pipefail
cd "$(dirname "$0")"

KIROCC_VERSION="v0.15.0"     # kirocc release bundled with the Windows build
TARGET="${1:-all}"
BUILD="build"
DIST="dist"

# ---------------------------------------------------------------------------
# Shared: app icon PNG (drawn by assets/icon.swift)
# ---------------------------------------------------------------------------
make_icon_png() {
  [[ -f $BUILD/icon.png ]] && return
  mkdir -p "$BUILD"
  xcrun swift assets/icon.swift "$BUILD/icon.png"
}

# ---------------------------------------------------------------------------
# macOS
# ---------------------------------------------------------------------------
build_mac() {
  echo "==> macOS"
  local app="$DIST/Claude Switch.app"
  rm -rf "$app" "$DIST/Claude-Switch-macOS.zip" "$BUILD/mac"
  mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$BUILD/mac/AppIcon.iconset"
  cp macos/Info.plist "$app/Contents/Info.plist"

  make_icon_png
  for s in 16 32 128 256 512; do
    sips -z $s $s "$BUILD/icon.png" --out "$BUILD/mac/AppIcon.iconset/icon_${s}x${s}.png" >/dev/null
    sips -z $((s*2)) $((s*2)) "$BUILD/icon.png" --out "$BUILD/mac/AppIcon.iconset/icon_${s}x${s}@2x.png" >/dev/null
  done
  iconutil -c icns "$BUILD/mac/AppIcon.iconset" -o "$app/Contents/Resources/AppIcon.icns"

  for arch in arm64 x86_64; do
    if ! xcrun swiftc -O -swift-version 5 -parse-as-library -target "$arch-apple-macos13.0" \
         macos/ClaudeSwitch.swift -o "$BUILD/mac/ClaudeSwitch-$arch" 2> "$BUILD/mac/swiftc-$arch.log"; then
      grep -v libswiftCompatibilityPacks "$BUILD/mac/swiftc-$arch.log"; echo "macOS build failed"; exit 1
    fi
  done
  lipo -create "$BUILD/mac/ClaudeSwitch-arm64" "$BUILD/mac/ClaudeSwitch-x86_64" -output "$app/Contents/MacOS/ClaudeSwitch"
  codesign --force --deep -s - "$app"

  mkdir -p "$BUILD/mac/pkg"
  cp -R "$app" "$BUILD/mac/pkg/"
  cp macos/README.md "$BUILD/mac/pkg/README.md"
  (cd "$BUILD/mac/pkg" && ditto -c -k --norsrc --noextattr --noqtn . "../../../$DIST/Claude-Switch-macOS.zip")
  echo "    $app"
  echo "    $DIST/Claude-Switch-macOS.zip"
}

# ---------------------------------------------------------------------------
# Windows: ClaudeSwitch.exe (C#, .NET Framework 4.8) + NSIS installer
# ---------------------------------------------------------------------------
build_windows() {
  echo "==> Windows"
  command -v go >/dev/null       || { echo "Go is required (brew install go)"; exit 1; }
  command -v dotnet >/dev/null   || { echo ".NET SDK is required (brew install dotnet)"; exit 1; }
  command -v makensis >/dev/null || { echo "NSIS is required (brew install makensis)"; exit 1; }
  local win="$BUILD/win"
  local version
  version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' windows/ClaudeSwitch.csproj)
  rm -rf "$win" "$DIST/ClaudeSwitchSetup.exe"
  mkdir -p "$win/kirocc" "$DIST"

  # kirocc has no official Windows release -> cross-compile it (pure Go, no cgo).
  for arch in amd64 arm64; do
    echo "    compiling kirocc $KIROCC_VERSION for windows/$arch"
    GOOS=windows GOARCH=$arch CGO_ENABLED=0 GOFLAGS=-trimpath GOBIN= \
      go install -ldflags "-s -w" "github.com/d-kuro/kirocc/cmd/kirocc@$KIROCC_VERSION"
    cp "$(go env GOPATH)/bin/windows_$arch/kirocc.exe" "$win/kirocc/kirocc-$arch.exe"
  done
  cp "$(go env GOMODCACHE)/github.com/d-kuro/kirocc@$KIROCC_VERSION/LICENSE" "$win/kirocc/kirocc-LICENSE.txt"
  chmod u+w "$win/kirocc/kirocc-LICENSE.txt"

  echo "    drawing icon"
  xcrun swift assets/icon.swift "$win/ClaudeSwitch.ico"

  echo "    compiling ClaudeSwitch.exe $version"
  dotnet build windows/ClaudeSwitch.csproj -c Release -nologo -v quiet \
    -o "$win/app" -p:IconPath="$PWD/$win/ClaudeSwitch.ico"
  rm -rf windows/obj windows/bin

  echo "    packaging installer"
  makensis -V2 -DVERSION="$version" -DAPPDIR="$PWD/$win/app" -DKIROCCDIR="$PWD/$win/kirocc" \
    -DICON="$PWD/$win/ClaudeSwitch.ico" -DOUTFILE="$PWD/$DIST/ClaudeSwitchSetup.exe" windows/installer/ClaudeSwitch.nsi
  echo "    $DIST/ClaudeSwitchSetup.exe"
}

case "$TARGET" in
  mac|macos) build_mac ;;
  win|windows) build_windows ;;
  all) build_mac; build_windows ;;
  *) echo "usage: ./build.sh [mac|windows|all]"; exit 1 ;;
esac
rm -rf "$BUILD"

# Release folder (e.g. v2.0/) with the shareable builds.
VERSION=$(sed -n 's:.*<key>CFBundleShortVersionString</key><string>\(.*\)</string>.*:\1:p' macos/Info.plist)
RELEASE="v$VERSION"
mkdir -p "$RELEASE"
for f in "$DIST/Claude-Switch-macOS.zip" "$DIST/ClaudeSwitchSetup.exe"; do
  [[ -f $f ]] && cp "$f" "$RELEASE/"
done
echo "==> $RELEASE/"
ls -1 "$RELEASE" | sed 's/^/    /'
echo "Done."
