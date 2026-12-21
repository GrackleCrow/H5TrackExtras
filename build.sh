#!/usr/bin/env bash
# Builds H5TrackExtras.dll with Mono's csc against your own copy of the game and H5 Core's Harmony (H5TL.Harmony.dll).
# usage: ./build.sh [output folder]    GAME=<NASCAR Heat 5 folder> when it is not in the default Steam library
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/NASCAR Heat 5}"
[ -d "$GAME" ] && GAME="$(cd "$GAME" && pwd)"
M="$GAME/NASCARHeat5_Data/Managed"
HARMONY="$GAME/H5TrackLoader/H5TL.Harmony.dll"
for f in "$M/Assembly-CSharp.dll" "$HARMONY"; do [ -f "$f" ] || { echo "not found: $f (set GAME, install H5 Core)" >&2; exit 1; }; done
OUT="${1:-$HERE/build}"
mkdir -p "$OUT"
OUT="$(cd "$OUT" && pwd)"
refs=()
for f in "$M"/UnityEngine*.dll "$M"/TextMeshPro*.dll; do [ -f "$f" ] && refs+=("-r:$f"); done
cd "$HERE/src"
mapfile -t srcs < <(find . -name '*.cs' | sort)
csc -noconfig -nologo -target:library -optimize -nostdlib -out:"$OUT/H5TrackExtras.dll" \
  "-r:$M/mscorlib.dll" "-r:$M/System.dll" "-r:$M/System.Core.dll" "-r:$M/Assembly-CSharp.dll" "-r:$HARMONY" "${refs[@]}" "${srcs[@]}"
sha256sum "$OUT/H5TrackExtras.dll"
