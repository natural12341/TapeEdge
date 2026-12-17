#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
app="build/Tape Edge.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp macos/Info.plist "$app/Contents/"
cp PRIVACY.md TERMS.md LICENSE.md CONTACT.md README.md "$app/Contents/Resources/"
swift --version
for arch in arm64 x86_64; do
  xcrun swiftc -parse-as-library -swift-version 5 -O -target "$arch-apple-macos13.0" macos/Feed.swift macos/Tape.swift -o "build/TapeEdge-$arch"
done
exe="$app/Contents/MacOS/TapeEdge"
xcrun lipo -create build/TapeEdge-arm64 build/TapeEdge-x86_64 -output "$exe"
xcrun lipo "$exe" -verify_arch arm64 x86_64
cp macos/Edge.icns "$app/Contents/Resources/"
codesign --force --sign - "$app"
codesign --verify --strict "$app"
fixture="$(mktemp -d)"
mkdir -p "$fixture/sessions/2026/12/17"
id="00000000-0000-4000-8000-000000000001"
printf '{"id":"%s","thread_name":"Demo"}\n' "$id" > "$fixture/session_index.jsonl"
printf '{"timestamp":"2026-01-03T11:10:00.000Z","type":"event_msg","payload":{"type":"token_count","rate_limits":{"limit_id":"codex","primary":{"used_percent":25,"window_minutes":10080,"resets_at":4102444800}}}}\n' > "$fixture/sessions/2026/12/17/rollout-demo-$id.jsonl"
"$exe" --self-check "$fixture"
mkdir -p "build/share/Tape Edge"
ditto "$app" "build/share/Tape Edge/Tape Edge.app"
cp PRIVACY.md TERMS.md LICENSE.md CONTACT.md README.md "build/share/Tape Edge/"
ditto -c -k --keepParent --norsrc "build/share/Tape Edge" build/TapeEdge-macOS.zip
shasum -a 256 build/TapeEdge-macOS.zip
