#!/bin/sh
# Compila el juego y genera dist/AnyaEdgeMaster.html. Requiere blood 0.0.27,
# clang 16+, wasm-ld y python3.
set -eu
cd "$(dirname "$0")"
mkdir -p dist
blood build anya.main --target wasm32-unknown-unknown --emit cdylib -o dist/anya.wasm
python3 -I tools/bundle.py dist/anya.wasm dist/AnyaEdgeMaster.html
rm dist/anya.wasm
echo "Listo: dist/AnyaEdgeMaster.html"
