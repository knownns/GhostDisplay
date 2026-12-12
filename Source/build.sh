#!/usr/bin/env sh
# Build (Linux/WSL): sudo apt install mono-mcs mono-devel nsis
set -e
cd "$(dirname "$0")"
OUT=../Installer
mkdir -p "$OUT"
mcs -target:winexe -sdk:4.5 -platform:x64 -optimize+ -out:GhostDisplay.exe \
    -win32icon:app.ico -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Core.dll -r:System.Management.dll *.cs
makensis -V2 setup.nsi
cp GhostDisplay.exe "$OUT/Ghost-Display-Tuner-1.2.0-portable.exe"
mv Ghost-Display-Tuner-Setup-1.2.0-x64.exe "$OUT/"
rm GhostDisplay.exe
(cd "$OUT" && sha256sum *.exe > SHA256SUMS.txt)
echo "OK -> $OUT"
