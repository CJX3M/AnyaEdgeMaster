#!/usr/bin/env python3
"""Empaqueta el wasm y las imágenes en un único HTML que se abre con doble clic."""
import base64, json, pathlib, sys

wasm, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
web = pathlib.Path(__file__).resolve().parent.parent / "web"
repo = web.parent.parent
b64 = lambda p: base64.b64encode(p.read_bytes()).decode()
images = ["data:image/png;base64," + b64(repo / line) for line in (web / "images.txt").read_text().split("\n") if line]
html = (web / "index.html").read_text(encoding="utf-8")
html = html.replace("__WASM__", b64(wasm)).replace("__IMAGES__", json.dumps(images))
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text(html, encoding="utf-8")
