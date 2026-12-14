#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
app=build/GatherInk.app
rm -rf "$app" build/Brand.iconset
mkdir -p "$app/Contents/"{MacOS,Resources} build/Brand.iconset
cp Info.plist "$app/Contents/"
cp ../LICENSE README.md "$app/Contents/Resources/"
swift Icon.swift
xcrun swiftc -swift-version 5 Sources/Engine.swift Tests/main.swift -o build/check-interactions
build/check-interactions
iconutil -c icns build/Brand.iconset -o "$app/Contents/Resources/GatherInk.icns"
for cpu in arm64 x86_64; do
  xcrun swiftc -swift-version 5 -target "$cpu-apple-macos13.0" -O Sources/*.swift -o "build/GatherInk-$cpu"
done
exe="$app/Contents/MacOS/GatherInk"
lipo -create build/GatherInk-{arm64,x86_64} -output "$exe"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
lipo -info "$exe"
"$exe" --self-test
ditto -c -k --norsrc --keepParent "$app" build/GatherInk-0.1.1-macOS-universal.zip
shasum -a 256 build/GatherInk-0.1.1-macOS-universal.zip
