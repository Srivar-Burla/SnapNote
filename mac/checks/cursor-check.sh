#!/bin/bash
# Checks that the crosshair stays on screen everywhere in the capture overlay, up to the top edge.
#   bash mac/checks/cursor-check.sh [path to a main.swift] [asis] [background] [background-inactive] [reactivate]
# Builds in a temporary folder; the installed SnapNote is not touched. Leave the Mac alone while it runs.
HERE="$(cd "$(dirname "$0")" && pwd)"
SRC="${1:-$HERE/../main.swift}"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
A="$T/CursorCheck.app/Contents"; mkdir -p "$A/MacOS"
cat > "$A/Info.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>local.linework.snapnote.cursorcheck</string>
<key>CFBundleName</key><string>CursorCheck</string><key>CFBundleExecutable</key><string>CursorCheck</string>
<key>CFBundlePackageType</key><string>APPL</string><key>LSUIElement</key><true/><key>NSHighResolutionCapable</key><true/>
</dict></plist>
P
mkdir "$T/src"
grep -v -e '^let application = ' -e '^let controller = ' -e '^application\.' -e '^UserDefaults\.standard\.set' "$SRC" > "$T/src/main.swift"
cat "$HERE/cursor-harness.swift" >> "$T/src/main.swift"
build() {
  xcrun swiftc -swift-version 5 -target "$(uname -m)-apple-macos12.3" "$@" -o "$A/MacOS/CursorCheck" "$T/src/main.swift" \
    -framework AppKit -framework Carbon -framework CoreImage -framework ApplicationServices -framework ScreenCaptureKit
}
if ! build 2>"$T/err"; then
  ok=0
  for sdk in $(ls -d /Library/Developer/CommandLineTools/SDKs/MacOSX[0-9]*.sdk 2>/dev/null | sort -r); do
    if build -sdk "$sdk" 2>"$T/err"; then ok=1; break; fi
  done
  [ $ok = 1 ] || { grep error: "$T/err" | head -20; exit 2; }
fi
shift; [ $# -gt 0 ] || set -- asis
worst=0
for v in "$@"; do
  echo; VARIANT="$v" "$A/MacOS/CursorCheck"; code=$?
  [ $code -gt $worst ] && worst=$code
  [ $code -ge 2 ] && break      # in use, stopped or timed out: leave the Mac alone
  export IDLE_OK=1
  sleep 1
done
exit $worst
