#!/bin/sh
# Builds the city and the palace outside Unity, then photographs them. K=1 the King reigns, K=0 he has fallen.
# Usage: K=1 Tools/preview_city/make.sh near near_n vista vista_n
set -e
here=$(cd "$(dirname "$0")" && pwd); root=$(cd "$here/../.." && pwd)
[ -d "$here/node_modules/three" ] || (cd "$here" && npm install --no-save three)
[ -f "$here/Asphalt.jpg" ] || { echo "Copy the asphalt photo from Assets/Art to $here/Asphalt.jpg (any tiling asphalt will do)."; exit 1; }
cd "$root/Tools/checks/city"; dotnet run -c Release
cp palace*.bin city.bin mats.json ./*.rgba "$here/"; cp "$root/Assets/Resources/LampStone.hlsl" "$here/"
cd "$here"; KK=${K:-1} python3 shot.py "$@"
