#!/bin/bash
# Сборка на Linux: программа, полный установщик и маленький патч. Нужны .NET SDK 10 и Docker (или makensis).
# ./build.sh        всё
# ./build.sh patch  только патч, быстро
set -e; cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1; DOTNET=$(command -v dotnet || echo /root/.dotnet/dotnet)
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Govori.csproj)
rm -rf dist/app; "$DOTNET" publish src -c Release -o dist/app
nsis() {
  if command -v makensis >/dev/null; then makensis -V2 -DVERSION="$VERSION" -DBASE="$BASE" "$1"; return; fi
  docker image inspect govori-nsis >/dev/null 2>&1 || docker build -q -t govori-nsis - < nsis.Dockerfile
  docker run --rm -v "$PWD:/s" -w /s govori-nsis makensis -V2 -DVERSION="$VERSION" -DBASE="$BASE" "$1"
}
# Патч содержит только файлы Govori.*. Если изменились .NET или библиотеки, нужен полный установщик.
runtime() { (cd dist/app && find . -type f ! -name 'Govori.*' | LC_ALL=C sort | xargs -d '\n' sha256sum | sha256sum | cut -d' ' -f1); }
# В runtime.sha256: сумма библиотек и версия, в которой они появились. На более старые патч не ставится.
NOW=$(runtime); [ -f runtime.sha256 ] || echo "$NOW $VERSION" > runtime.sha256
read -r OLD BASE < runtime.sha256
if [ "$NOW" = "$OLD" ]; then nsis patch.nsi
else
  echo "ВНИМАНИЕ: изменились библиотеки, патч не собран. Нужен полный установщик."
  [ "$1" = patch ] && exit 1
  echo "$NOW $VERSION" > runtime.sha256
fi
[ "$1" = patch ] || nsis installer.nsi
ls -lh dist/*.exe
