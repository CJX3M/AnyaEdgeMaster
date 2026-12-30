#!/usr/bin/env python3
"""Genera src/data.blood a partir de los archivos binarios de Unity.

Uso (desde la raíz del repositorio):
    pip install UnityPy
    python3 -I blood/tools/convert.py .

Lee la jerarquía y las 4 AnimationClip de Assets/Anya.prefab, la cámara y el
fondo de Assets/scene1.unity. Los pivotes de sprite salen de Library/metadata
(comprobados contra Anya.scml).
"""
import math
import os
import re
import sys

import UnityPy

root = sys.argv[1] if len(sys.argv) > 1 else "."
CLIPS = ["Idle", "Start Walk Fwd Right", "Walk Fwd Right", "Stop Walk Fwd Right"]


def load(path):
    env = UnityPy.load(os.path.join(root, path))
    return env, {o.path_id: o for o in env.objects}


def tree(o):
    return o.read_typetree()


# --- sprites: nombre de archivo y pivote desde Anya.scml ----------------------
scml = open(os.path.join(root, "Assets/Anya.scml"), encoding="utf-8").read()
files = {}
for m in re.finditer(r'<file id="\d+" name="Anya/([^"]+)\.png" width="(\d+)" height="(\d+)" pivot_x="([^"]+)" pivot_y="([^"]+)"', scml):
    name, w, h, px, py = m.groups()
    files[name] = (int(w), int(h), float(px), float(py))

# --- prefab -------------------------------------------------------------------
env, objs = load("Assets/Anya.prefab")
gos, transforms, renderers = {}, {}, {}
for pid, o in objs.items():
    kind = o.type.name
    if kind == "GameObject":
        gos[pid] = tree(o)
    elif kind == "Transform":
        transforms[pid] = tree(o)
    elif kind == "SpriteRenderer":
        d = tree(o)
        renderers[d["m_GameObject"]["m_PathID"]] = d


def sprite_name(go_name):
    # "_0004_Cabeza_000" usa la imagen "_0004_Cabeza".
    return go_name if go_name in files else re.sub(r"_000$", "", go_name)


nodes, index, path_index, sprites = [], {}, {}, []


def visit(tid, parent, path):
    t = transforms[tid]
    go_id = t["m_GameObject"]["m_PathID"]
    go = gos[go_id]
    name = go["m_Name"]
    here = path + [name] if parent >= 0 else []
    sprite = -1
    if go_id in renderers and renderers[go_id]["m_Enabled"]:
        s = sprite_name(name)
        if s not in sprites:
            sprites.append(s)
        sprite = sprites.index(s)
    p, q, sc = t["m_LocalPosition"], t["m_LocalRotation"], t["m_LocalScale"]
    i = len(nodes)
    nodes.append(dict(name=name, parent=parent, px=p["x"], py=p["y"], pz=p["z"],
                      qz=q["z"], qw=q["w"], sx=sc["x"], sy=sc["y"],
                      sprite=sprite, active=bool(go["m_IsActive"])))
    path_index["/".join(here)] = i
    for c in t["m_Children"]:
        visit(c["m_PathID"], i, here)


roots = [pid for pid, t in transforms.items()
         if t["m_Father"]["m_PathID"] == 0 and gos[t["m_GameObject"]["m_PathID"]]["m_Name"] == "Anya"]
visit(roots[0], -1, [])

# --- curvas -------------------------------------------------------------------
# canales: 0 px, 1 py, 2 pz, 3 qz, 4 qw, 5 activo
keys, curves, clips = [], [], {}


def finite(x):
    return x if math.isfinite(x) else 0.0


def add_curve(node, channel, curve, component):
    first = len(keys)
    for k in curve["m_Curve"]:
        pick = (lambda v: v[component]) if component else (lambda v: v)
        keys.append((k["time"], pick(k["value"]), finite(pick(k["inSlope"])), finite(pick(k["outSlope"]))))
    curves.append((node, channel, first, len(keys) - first))


for o in objs.values():
    if o.type.name != "AnimationClip":
        continue
    d = tree(o)
    first = len(curves)
    for c in d["m_PositionCurves"]:
        for ch, comp in ((0, "x"), (1, "y"), (2, "z")):
            add_curve(path_index[c["path"]], ch, c["curve"], comp)
    for c in d["m_RotationCurves"]:
        for ch, comp in ((3, "z"), (4, "w")):
            add_curve(path_index[c["path"]], ch, c["curve"], comp)
    for c in d["m_FloatCurves"]:
        assert c["attribute"] == "m_IsActive", c["attribute"]
        add_curve(path_index[c["path"]], 5, c["curve"], None)
    assert not d.get("m_ScaleCurves") and not d.get("m_EulerCurves") and not d.get("m_PPtrCurves")
    st = d["m_MuscleClip"] if "m_MuscleClip" in d else None
    settings = d.get("m_AnimationClipSettings") or st
    clips[d["m_Name"]] = (settings["m_StopTime"], settings["m_LoopTime"], first, len(curves) - first)

# --- escena -------------------------------------------------------------------
_, sobjs = load("Assets/scene1.unity")
camera = bg = anya = None
for o in sobjs.values():
    if o.type.name == "Camera":
        camera = tree(o)
    elif o.type.name == "Transform":
        d = tree(o)
        go = tree(sobjs[d["m_GameObject"]["m_PathID"]])
        if go["m_Name"] == "uglyBG":
            bg = d
        else:
            cam_t = d
    elif o.type.name == "PrefabInstance":
        mods = {m["propertyPath"]: float(m["value"]) for m in tree(o)["m_Modification"]["m_Modifications"]}
        anya = (mods["m_LocalPosition.x"], mods["m_LocalPosition.y"])


# --- salida -------------------------------------------------------------------
def f(x):
    s = repr(float(x))
    if "e" in s:
        s = f"{float(x):.20f}".rstrip("0")
        s += "0" if s.endswith(".") else ""
    return s


out = ["// GENERADO por tools/convert.py. No editar a mano.", "namespace anya", ""]


def table(name, type_name, rows):
    out.append(f"pub const {name}: [{type_name}; {len(rows)}] = [")
    out.extend(f"    {r}," for r in rows)
    out.append("]")
    out.append("")


table("NODES", "Node", [
    f"Node {{ parent: {n['parent']}, sprite: {n['sprite']}, active: {'true' if n['active'] else 'false'}, "
    f"px: {f(n['px'])}, py: {f(n['py'])}, pz: {f(n['pz'])}, qz: {f(n['qz'])}, qw: {f(n['qw'])}, "
    f"sx: {f(n['sx'])}, sy: {f(n['sy'])} }}" for n in nodes])
table("SPRITES", "Sprite", [
    f"Sprite {{ w: {f(files[s][0])}, h: {f(files[s][1])}, px: {f(files[s][2])}, py: {f(files[s][3])} }}"
    for s in sprites])
table("KEYS", "Key", [f"Key {{ t: {f(t)}, v: {f(v)}, a: {f(a)}, b: {f(b)} }}" for t, v, a, b in keys])
table("CURVES", "Curve", [f"Curve {{ node: {n}, channel: {c}, first: {a}, count: {b} }}" for n, c, a, b in curves])
table("CLIPS", "Clip", [
    f"Clip {{ length: {f(clips[n][0])}, loops: {'true' if clips[n][1] else 'false'}, "
    f"first: {clips[n][2]}, count: {clips[n][3]} }}" for n in CLIPS])

bgp, bgs = bg["m_LocalPosition"], bg["m_LocalScale"]
cp = cam_t["m_LocalPosition"]
col = camera["m_BackGroundColor"]
out += [
    f"pub const NODE_COUNT: u64 = {len(nodes)}",
    f"pub const BG_SPRITE: u64 = {len(sprites)}",
    f"pub const CAMERA_X: f64 = {f(cp['x'])}",
    f"pub const CAMERA_Y: f64 = {f(cp['y'])}",
    f"pub const CAMERA_SIZE: f64 = {f(camera['orthographic size'])}",
    f"pub const ANYA_X: f64 = {f(anya[0])}",
    f"pub const ANYA_Y: f64 = {f(anya[1])}",
    f"pub const BG_X: f64 = {f(bgp['x'])}",
    f"pub const BG_Y: f64 = {f(bgp['y'])}",
    f"pub const BG_SCALE_X: f64 = {f(bgs['x'])}",
    f"pub const BG_SCALE_Y: f64 = {f(bgs['y'])}",
    f"pub const BG_W: f64 = 1225.0",
    f"pub const BG_H: f64 = 464.0",
]
open(os.path.join(root, "blood/src/data.blood"), "w").write("\n".join(out) + "\n")

# Lista de imágenes para el empaquetado web (mismo orden que SPRITES + fondo).
open(os.path.join(root, "blood/web/images.txt"), "w").write(
    "".join(f"Assets/Anya/{s}.png\n" for s in sprites) + "Assets/uglyBG.png\n")
print(f"nodos={len(nodes)} sprites={len(sprites)} curvas={len(curves)} claves={len(keys)} color_camara={col}")
sys.stdout.flush()
os._exit(0)
