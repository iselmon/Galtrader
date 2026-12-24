#!/usr/bin/env bash
# Builds self-contained, single-file packages: server, console client and graphical client.
# Usage:  ./publish.sh                 (linux-x64 only)
#         ./publish.sh linux-x64 linux-arm64 osx-arm64 osx-x64 win-x64
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
rids=("$@")
[ ${#rids[@]} -eq 0 ] && rids=(linux-x64)
for rid in "${rids[@]}"; do
  out="$root/publish/$rid"
  echo "==> $rid -> $out"
  for proj in src/Galtrader.Server src/Galtrader.Client src/Galtrader.ClientGui; do
    dotnet publish "$root/$proj" -c Release -r "$rid" --self-contained true \
      -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
      -o "$out" -nologo -v q
  done
  cp "$root/galtrader.conf" "$root/README.md" "$out/"
  case "$rid" in
    linux*) chmod +x "$out/Galtrader.Server" "$out/Galtrader.Client" "$out/Galtrader.ClientGui" ;;
    osx*)   chmod +x "$out/Galtrader.Server" "$out/Galtrader.Client" "$out/Galtrader.ClientGui"
            cp "$root/macos-setup.sh" "$out/"
            # wrap the graphical client in an application bundle so Finder and the Dock treat it as an app
            app="$out/Galactic Trader.app"
            mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
            mv "$out/Galtrader.ClientGui" "$app/Contents/MacOS/Galtrader.ClientGui"
            cp "$root/src/Galtrader.ClientGui/macos/Info.plist" "$app/Contents/Info.plist"
            # publishing on a Mac signs ad hoc already; signing again is harmless
            if command -v codesign >/dev/null; then
              codesign --force --sign - "$out/Galtrader.Server" "$out/Galtrader.Client"
              codesign --force --deep --sign - "$app"
            fi ;;
  esac
  ls -lh "$out"
done
