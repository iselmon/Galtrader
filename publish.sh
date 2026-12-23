#!/usr/bin/env bash
# Builds self-contained, single-file server + client packages.
# Usage:  ./publish.sh                 (linux-x64 only)
#         ./publish.sh linux-x64 linux-arm64 osx-arm64 osx-x64 win-x64
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
rids=("$@")
[ ${#rids[@]} -eq 0 ] && rids=(linux-x64)
for rid in "${rids[@]}"; do
  out="$root/publish/$rid"
  echo "==> $rid -> $out"
  for proj in src/Galtrader.Server src/Galtrader.Client; do
    dotnet publish "$root/$proj" -c Release -r "$rid" --self-contained true \
      -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none \
      -o "$out" -nologo -v q
  done
  cp "$root/galtrader.conf" "$root/README.md" "$out/"
  case "$rid" in
    linux*) chmod +x "$out/Galtrader.Server" "$out/Galtrader.Client" ;;
    osx*)   chmod +x "$out/Galtrader.Server" "$out/Galtrader.Client"
            cp "$root/macos-setup.sh" "$out/"
            # publishing on a Mac signs ad hoc already; signing again is harmless
            command -v codesign >/dev/null && codesign --force --sign - "$out/Galtrader.Server" "$out/Galtrader.Client" ;;
  esac
  ls -lh "$out"
done
