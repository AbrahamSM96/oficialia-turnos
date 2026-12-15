#!/usr/bin/env bash
# Builds the desktop client for Windows (64-bit) from macOS/Linux/Windows.
#   self-contained : includes the .NET runtime; nothing to install on the office PCs
#   ReadyToRun     : precompiled code, faster start on the old CPUs
#
# Usage (repo root):  ./scripts/publish-desktop.sh [api-url]
#   api-url (optional) is written into appsettings.json, e.g. http://192.168.1.20:5102/
# Result: artifacts/Oficialia-win-x64.zip  -> copy to the PC, unzip, run Oficialia.exe
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$REPO_ROOT/artifacts/Oficialia-win-x64"
export PATH="$HOME/.dotnet:$PATH"

rm -rf "$OUT" "$OUT.zip"
dotnet publish "$REPO_ROOT/src/Oficialia.Desktop" -c Release -r win-x64 --self-contained \
    -p:PublishReadyToRun=true -p:DebugType=none -o "$OUT" | grep -E "error|->" || true

if [[ $# -ge 1 ]]; then
    # Point the client to the given API address.
    sed -i.bak "s|\"ApiBaseUrl\": \"[^\"]*\"|\"ApiBaseUrl\": \"$1\"|" "$OUT/appsettings.json"
    rm "$OUT/appsettings.json.bak"
fi

(cd "$REPO_ROOT/artifacts" && zip -qr "Oficialia-win-x64.zip" "Oficialia-win-x64")
echo "Created artifacts/Oficialia-win-x64.zip (API: $(grep -o '"ApiBaseUrl": "[^"]*"' "$OUT/appsettings.json"))"
