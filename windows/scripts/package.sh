#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
DOTNET="${DOTNET:-dotnet}"
arch=${1:-x64}
case "$arch" in
  x64) publish=artifacts/publish ;;
  arm64) publish=artifacts/publish-arm64 ;;
  *) echo "Usage: package.sh [x64|arm64]" >&2; exit 2 ;;
esac
archive="PicoPeg-win-$arch.zip"
lock_files=(ScreenMark.App/packages.lock.json ScreenMark.Core/packages.lock.json ScreenMark.Recording/packages.lock.json ScreenMark.Recording/Worker/packages.lock.json)
screenmark_lock_hashes=$(shasum -a 256 "${lock_files[@]}")
"$DOTNET" run --project ScreenMark.Core.Tests -c Release -p:RestoreLockedMode=true
"$DOTNET" run --project ScreenMark.Studio.Tests -c Release -p:RestoreLockedMode=true
"$DOTNET" run --project ScreenMark.Recording.Tests -c Release -p:RestoreLockedMode=true
"$DOTNET" restore ScreenMark.App --locked-mode
rm -rf "$publish"
rm -f "artifacts/$archive" "artifacts/$archive.sha256"
"$DOTNET" publish ScreenMark.App -c Release -m:1 -r "win-$arch" --no-restore --self-contained true -p:RestoreLockedMode=true -p:DebugType=None -p:DebugSymbols=false -o "$publish"
test "$screenmark_lock_hashes" = "$(shasum -a 256 "${lock_files[@]}")"
test -s "$publish/PicoPeg.exe"
for file in ScreenMark.Recording.Worker.exe ScreenMark.Recording.Worker.exe.config ScreenRecorderLib.dll ScreenRecorderLib.LICENSE.txt; do
  test -s "$publish/RecordingWorker/$file"
done
# Mixed-mode DLL must remain in its Framework worker, never in the .NET 10 host.
test ! -f "$publish/ScreenRecorderLib.dll"
cp -R docs "$publish/docs"
cp -R licenses "$publish/licenses"
cp ../LICENSE "$publish/LICENSE"
git rev-parse HEAD > "$publish/SOURCE-COMMIT.txt"
if [[ -n "$(git status --porcelain -- . ../VERSION ../LICENSE)" ]]; then
  echo "Working tree modified; test package only" >> "$publish/SOURCE-COMMIT.txt"
fi
(cd "$publish" && zip -qr "../$archive" .)
(cd artifacts && shasum -a 256 "$archive" > "$archive.sha256")
