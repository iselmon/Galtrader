#!/bin/sh
# One-time preparation of a Galtrader package on macOS.
#
# The packages are built on another machine, so the executables arrive without the
# execute bit, carry the "downloaded from the internet" quarantine flag, and are not
# code-signed. macOS (especially on Apple silicon) refuses to start unsigned binaries,
# so this script makes them executable, clears the quarantine flag and applies an
# ad-hoc signature. Run it once, in the folder that holds Galtrader.Server:
#
#     sh macos-setup.sh
#
# Then start the game:
#
#     ./Galtrader.Server
#     ./Galtrader.Client localhost:6417
set -e
cd "$(dirname "$0")"
for f in Galtrader.Server Galtrader.Client; do
  [ -f "$f" ] || { echo "$f not found in $(pwd)"; exit 1; }
  chmod +x "$f"
  xattr -d com.apple.quarantine "$f" 2>/dev/null || true
  codesign --force --sign - "$f"
  echo "prepared $f"
done
echo "Done. Start the server with ./Galtrader.Server and a client with ./Galtrader.Client localhost:6417"
