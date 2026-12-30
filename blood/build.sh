#!/bin/sh
# Compila el juego y genera dist/AnyaEdgeMaster.html. Requiere blood 0.0.27,
# clang 16+, wasm-ld y python3 con Pillow.
set -eu
cd "$(dirname "$0")"
mkdir -p dist out
blood build anya.main --target wasm32-unknown-unknown --emit cdylib -o out/anya.wasm
"${PYTHON:-python3}" -I tools/bundle.py out/anya.wasm dist/AnyaEdgeMaster.html
ls -l dist/AnyaEdgeMaster.html
