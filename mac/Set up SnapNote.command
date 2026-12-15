#!/bin/bash
# ---------------------------------------------------------------
#  SnapNote - one-time setup for macOS
#  Builds SnapNote.app in this folder from main.swift, using Apple's
#  own Swift compiler (Xcode Command Line Tools). Nothing else is
#  downloaded or installed.
#  If a step fails, see "If something goes wrong" in README.md.
# ---------------------------------------------------------------
cd "$(dirname "$0")" || exit 1
DIR="$(pwd)"

# SNAPNOTE_UNATTENDED=1 is set when SnapNote updates itself: no Terminal prompts then.
pause() { [ -n "$SNAPNOTE_UNATTENDED" ] || read -n 1 -s -r -p "$1"; }
fail() { echo; echo "[!] $1"; echo "    See README.md."; pause "Press any key to close."; exit 1; }

echo
echo "=== SnapNote setup ==="
echo

# Apple's Swift compiler comes with the Command Line Tools.
if ! xcrun --find swiftc >/dev/null 2>&1; then
  echo "Apple's Command Line Tools are needed to build SnapNote (a one-time, free install from Apple)."
  [ -n "$SNAPNOTE_UNATTENDED" ] || xcode-select --install 2>/dev/null
  fail "Finish the Command Line Tools install in the window that opened, then run this setup again."
fi
xcrun swiftc --version 2>&1 | head -1

# Quit a running copy so it can be replaced
osascript -e 'tell application "SnapNote" to quit' >/dev/null 2>&1
pkill -x SnapNote >/dev/null 2>&1

ARCH="$(uname -m)"
APP="$DIR/SnapNote.app"
# The signature requirement of the copy being replaced. macOS keeps Screen Recording and Accessibility
# for a new build only when its requirement is the same (certificate-signed builds; never ad-hoc ones).
OLD_REQ="$(codesign -d -r- "$APP" 2>/dev/null | grep '^designated')"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources" || fail "Could not create SnapNote.app here."

echo "Building SnapNote.app for $ARCH (about 30 seconds) ..."
build() {
  xcrun swiftc -O -swift-version 5 -target "$ARCH-apple-macos12.3" "$@" \
    -o "$APP/Contents/MacOS/SnapNote" main.swift \
    -framework AppKit -framework Carbon -framework CoreImage -framework ApplicationServices -framework ScreenCaptureKit
}
# Some Command Line Tools ship an SDK newer than their own compiler ("this SDK is not supported by the
# compiler"). If the default SDK fails, try the other SDKs that are installed, newest first.
ERR="${TMPDIR:-/tmp}/snapnote-build-$$.txt"
if ! build 2>"$ERR"; then
  built=0
  for sdk in $(ls -d /Library/Developer/CommandLineTools/SDKs/MacOSX[0-9]*.sdk 2>/dev/null | sort -r); do
    echo "The default SDK didn't work; trying $(basename "$sdk") ..."
    if build -sdk "$sdk" 2>>"$ERR"; then built=1; break; fi
  done
  if [ $built -ne 1 ]; then
    head -40 "$ERR"
    rm -f "$ERR"
    fail "The build failed. Send the messages above to Claude."
  fi
fi
rm -f "$ERR"

cp AppIcon.icns "$APP/Contents/Resources/AppIcon.icns"
cat > "$APP/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>SnapNote</string>
  <key>CFBundleDisplayName</key><string>SnapNote</string>
  <key>CFBundleIdentifier</key><string>local.linework.snapnote</string>
  <key>CFBundleVersion</key><string>0.9.1</string>
  <key>CFBundleShortVersionString</key><string>0.9.1</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleExecutable</key><string>SnapNote</string>
  <key>CFBundleIconFile</key><string>AppIcon</string>
  <key>LSMinimumSystemVersion</key><string>12.3</string>
  <key>LSUIElement</key><true/>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST

# Signature. With the SnapNote signing certificate (made once by "Make SnapNote signing
# certificate.command", free, stays on this Mac) every build carries the same signature, so macOS
# keeps Screen Recording and Accessibility across updates. Without it: an ad-hoc signature, and
# macOS treats each rebuild as a new app. SNAPNOTE_ADHOC=1 forces ad-hoc signing.
# Only this certificate is ever used: never the old "snapnote-signing" keychain from SnapNote 0.2.
SIGN_DIR="$HOME/Library/Application Support/SnapNote/signing"
SIGN_KC="$SIGN_DIR/snapnote-local.keychain-db"
SIGN_NAME="SnapNote Local Signing"
SIGNED=""
if [ -z "$SNAPNOTE_ADHOC" ] && [ ! -f "$SIGN_KC" ] && [ -f "$DIR/Make SnapNote signing certificate.command" ]; then
  echo "Making the SnapNote signing certificate (one time, no prompts) ..."
  /bin/bash "$DIR/Make SnapNote signing certificate.command" >/dev/null 2>&1 || echo "(Couldn't make it; using an ad-hoc signature.)"
fi
if [ -z "$SNAPNOTE_ADHOC" ] && [ -f "$SIGN_KC" ] && [ -f "$SIGN_DIR/keychain-password" ] \
   && security unlock-keychain -p "$(cat "$SIGN_DIR/keychain-password")" "$SIGN_KC" 2>/dev/null; then
  # codesign only finds identities in keychains on the search list, so the SnapNote keychain
  # joins the list just for the moment of signing, and the list is put back right after.
  KC_LIST=()
  while IFS= read -r line; do
    line="${line#"${line%%[![:space:]]*}"}"; line="${line#\"}"; line="${line%\"}"
    [ -n "$line" ] && [ "$line" != "$SIGN_KC" ] && KC_LIST+=("$line")
  done < <(security list-keychains -d user)
  restore_kc() { security list-keychains -d user -s "${KC_LIST[@]}"; security lock-keychain "$SIGN_KC" 2>/dev/null; }
  trap restore_kc EXIT
  security list-keychains -d user -s "${KC_LIST[@]}" "$SIGN_KC"
  if codesign --force --keychain "$SIGN_KC" --sign "$SIGN_NAME" \
       --identifier local.linework.snapnote "$APP" >/dev/null 2>&1; then
    SIGNED="$SIGN_NAME"
  else
    echo "(The SnapNote certificate could not sign; using an ad-hoc signature instead.)"
  fi
  restore_kc
  trap - EXIT
fi
if [ -z "$SIGNED" ]; then
  codesign --force --sign - --identifier local.linework.snapnote "$APP" >/dev/null 2>&1 || echo "(Signing skipped; the app still runs.)"
  SIGNED="ad-hoc"
fi
echo "Signed: $SIGNED"
# A switch of signature (ad-hoc builds, or the first build with the certificate) leaves macOS holding
# entries for an app that no longer exists: the switch looks on but doesn't count. Clear SnapNote's own
# entries then, so macOS asks afresh. Between two builds with the same certificate they are kept.
NEW_REQ="$(codesign -d -r- "$APP" 2>/dev/null | grep '^designated')"
KEPT=""
[ "$SIGNED" != "ad-hoc" ] && [ -n "$NEW_REQ" ] && [ "$NEW_REQ" = "$OLD_REQ" ] && KEPT=1
if [ -z "$KEPT" ]; then
  tccutil reset ScreenCapture local.linework.snapnote >/dev/null 2>&1
  tccutil reset Accessibility local.linework.snapnote >/dev/null 2>&1
fi
# Remove window state saved by older builds; it was encrypted with a Keychain key and made macOS ask for the
# Keychain password after each rebuild. SnapNote 0.3 and later save no window state.
rm -rf "$HOME/Library/Saved Application State/local.linework.snapnote.savedState" 2>/dev/null
defaults write local.linework.snapnote NSQuitAlwaysKeepsWindows -bool false 2>/dev/null
# Files from a downloaded zip are quarantined; clear that for this folder only.
xattr -dr com.apple.quarantine "$DIR" 2>/dev/null
touch "$APP"

echo
echo "Setup finished. Opening SnapNote ..."
open "$APP"
echo
echo "SnapNote lives in the menu bar (crop-marks icon). Press Control+Shift+S to capture."
if [ -n "$KEPT" ]; then
  echo "Screen Recording and Accessibility carry over from the previous build."
else
  echo "macOS asks to allow Screen Recording once: allow it, then click Restart SnapNote"
  echo "in the SnapNote window. README.md has the full checklist."
fi
echo
pause "Press any key to close."
echo
