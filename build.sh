#!/bin/bash
# Сборка на Linux: программа и установщик. Нужны .NET SDK 10 и makensis.
set -e; cd "$(dirname "$0")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1; DOTNET=$(command -v dotnet || echo /root/.dotnet/dotnet)
rm -rf dist/app; "$DOTNET" publish src -c Release -o dist/app
if command -v makensis >/dev/null; then makensis -V2 installer.nsi
else docker image inspect govori-nsis >/dev/null 2>&1 || docker build -q -t govori-nsis - < nsis.Dockerfile
  docker run --rm -v "$PWD:/s" -w /s govori-nsis makensis -V2 installer.nsi; fi
ls -lh dist/Govori-Setup.exe
