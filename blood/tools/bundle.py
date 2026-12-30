#!/usr/bin/env python3
"""Mete el wasm y las imagenes (reducidas y en WebP) dentro de un unico HTML.

Uso: python3 tools/bundle.py juego.wasm salida.html   (requiere Pillow: pip install pillow)
"""
import base64
import io
import json
import os
import sys

from PIL import Image

BLOOD = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(os.path.dirname(BLOOD), "Assets")


def encode(path):
    with Image.open(os.path.join(ASSETS, path)) as image:
        image = image.convert("RGBA")
        if path.startswith("Art/Characters/"):
            scale = 0.6
        elif path.startswith("Art/Backgrounds/"):
            scale = min(1.0, 1080.0 / image.height)
        else:
            scale = 1.0
        if scale < 1.0:
            size = (round(image.width * scale), round(image.height * scale))
            image = image.resize(size, Image.LANCZOS)
        out = io.BytesIO()
        image.save(out, "WEBP", quality=88, method=4, lossless=path.startswith("Resources/Anya/"))
    return "data:image/webp;base64," + base64.b64encode(out.getvalue()).decode("ascii")


def main():
    wasm_path, out_path = sys.argv[1], sys.argv[2]
    with open(os.path.join(BLOOD, "web", "index.html"), encoding="utf-8") as f:
        page = f.read()
    with open(os.path.join(BLOOD, "web", "images.json"), encoding="utf-8") as f:
        images = json.load(f)
    with open(wasm_path, "rb") as f:
        wasm = base64.b64encode(f.read()).decode("ascii")
    entries = [{"src": encode(i["path"]), "w": i["w"], "h": i["h"]} for i in images]
    page = page.replace("__WASM__", wasm).replace("__IMAGES__", json.dumps(entries))
    with open(out_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(page)


if __name__ == "__main__":
    main()
