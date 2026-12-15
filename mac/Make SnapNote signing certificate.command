#!/bin/bash
# ---------------------------------------------------------------
#  SnapNote - one-time signing certificate (free, stays on this Mac)
#
#  macOS remembers Screen Recording and Accessibility by an app's signature.
#  A fresh ad-hoc signature on every build looks like a new app, so macOS asked
#  again after each update. This makes one self-signed "SnapNote Local Signing"
#  certificate, used only to sign SnapNote, so every build carries the same
#  signature and permissions survive updates.
#
#  - Lives in its own keychain: ~/Library/Application Support/SnapNote/signing/
#  - That keychain is NOT added to your keychain list, so nothing else sees it
#    and nothing asks you for it. Its password is a random one kept beside it.
#  - No Apple account, no paid Developer ID, nothing is uploaded.
#  - It has nothing to do with the old "snapnote-signing" keychain from SnapNote
#    0.2, which is never used again.
#  "Set up SnapNote.command" runs this by itself the first time.
#  To undo: delete the signing folder above and run setup again (ad-hoc signing).
# ---------------------------------------------------------------
SIGN_DIR="$HOME/Library/Application Support/SnapNote/signing"
KC="$SIGN_DIR/snapnote-local.keychain-db"
PASS_FILE="$SIGN_DIR/keychain-password"
NAME="SnapNote Local Signing"
OPENSSL=/usr/bin/openssl   # Apple's LibreSSL: its .p12 files import cleanly

if [ -f "$KC" ] && [ -f "$PASS_FILE" ]; then
  echo "The SnapNote signing certificate already exists."
  exit 0
fi

set -e
mkdir -p "$SIGN_DIR"; chmod 700 "$SIGN_DIR"
umask 077
# A half-made attempt (keychain without its password, or the other way round) is set aside, never reused.
if [ -e "$KC" ] || [ -e "$PASS_FILE" ]; then
  OLD="$SIGN_DIR/old-$(date +%Y%m%d-%H%M%S)"; mkdir -p "$OLD"
  mv "$KC" "$PASS_FILE" "$OLD/" 2>/dev/null || true
fi
PASS="$($OPENSSL rand -hex 24)"
printf '%s' "$PASS" > "$PASS_FILE"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT

cat > "$TMP/cert.cfg" <<CFG
[req]
distinguished_name = dn
x509_extensions = ext
prompt = no
[dn]
CN = $NAME
[ext]
basicConstraints = critical, CA:false
keyUsage = critical, digitalSignature
extendedKeyUsage = critical, codeSigning
CFG
$OPENSSL req -x509 -newkey rsa:2048 -nodes -days 3650 -sha256 \
  -keyout "$TMP/key.pem" -out "$TMP/cert.pem" -config "$TMP/cert.cfg" 2>/dev/null
$OPENSSL pkcs12 -export -inkey "$TMP/key.pem" -in "$TMP/cert.pem" -name "$NAME" \
  -out "$TMP/id.p12" -passout pass:"$PASS"

# Remember the keychain list, because create-keychain adds the new one to it.
SEARCH=()
while IFS= read -r line; do
  line="${line#"${line%%[![:space:]]*}"}"; line="${line#\"}"; line="${line%\"}"
  [ -n "$line" ] && SEARCH+=("$line")
done < <(security list-keychains -d user)

security create-keychain -p "$PASS" "$KC"
security list-keychains -d user -s "${SEARCH[@]}"      # put the list back as it was
security set-keychain-settings "$KC"                    # no auto-lock timer
# Check the saved password really opens it, before anything depends on it.
security lock-keychain "$KC"
if ! security unlock-keychain -p "$(cat "$PASS_FILE")" "$KC"; then
  echo "[!] The new keychain doesn't open with its saved password. Nothing else was changed."
  exit 1
fi
security import "$TMP/id.p12" -k "$KC" -P "$PASS" -T /usr/bin/codesign >/dev/null
security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k "$PASS" "$KC" >/dev/null
security lock-keychain "$KC"

# No trust step: codesign signs with an untrusted self-signed certificate, and the
# signature stays the same on every build, which is what macOS permissions follow.
echo
echo "Done. Run \"Set up SnapNote.command\" to rebuild SnapNote with this signature."
echo "Allow Screen Recording once more after that rebuild; later updates keep it."
