#!/usr/bin/env python3
"""Genera src/data_*.blood y web/images.json a partir de los assets del proyecto Unity.

Uso (desde blood/): python3 tools/convert.py
Solo usa la biblioteca estandar. Las rutas salen de la posicion de este archivo.
"""
import glob
import json
import os
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
BLOOD = os.path.dirname(HERE)
ASSETS = os.path.join(os.path.dirname(BLOOD), "Assets")

HEADER = "// GENERADO por tools/convert.py. No editar a mano.\nnamespace anya\n\n"


def png_size(path):
    with open(path, "rb") as f:
        head = f.read(24)
    return struct.unpack(">II", head[16:24])


def num(v):
    s = repr(float(v))
    if "e" in s:
        s = "%.12f" % float(v)
    return s


def array(name, typ, items):
    body = "".join("    %s,\n" % i for i in items)
    return "pub const %s: [%s; %d] = [\n%s]\n\n" % (name, typ, len(items), body)


def write(name, text):
    with open(os.path.join(BLOOD, "src", name), "w", encoding="utf-8", newline="\n") as f:
        f.write(HEADER + text)


def main():
    rig = json.load(open(os.path.join(ASSETS, "Resources/Anya/anya_rig.json"), encoding="utf-8"))
    anim = json.load(open(os.path.join(ASSETS, "Resources/Anya/anya_anim.json"), encoding="utf-8"))

    images = []  # rutas relativas a Assets
    index = {}

    def image(rel):
        if rel not in index:
            w, h = png_size(os.path.join(ASSETS, rel))
            index[rel] = len(images)
            images.append({"path": rel, "w": w, "h": h})
        return index[rel]

    # ---- rig
    bones = [b["name"] for b in rig["bones"]]
    bone_items = []
    for b in rig["bones"]:
        parent = bones.index(b["parent"]) if b["parent"] else -1
        bone_items.append("BoneDef { parent: %d, x: %s, y: %s, angle: %s }" % (parent, num(b["x"]), num(b["y"]), num(b["angle"])))
    unit = rig["unit"]
    secondary = {
        "_0002_Cabello": (110, 6, 50),
        "_0011_Falta-abierta-trasero": (160, 8, 40),
        "_0016_Falda-Abierta-2-derecha-": (220, 10, 35),
        "_0017_Falda-abierta-2-iqzuierda": (220, 10, 35),
    }
    part_items = []
    sword_part = -1
    for n, p in enumerate(rig["parts"]):
        rel = "Resources/Anya/sword.png" if p["sprite"] == "sword" else "Resources/Anya/Parts/%s.png" % p["sprite"]
        img = image(rel)
        if p["name"] == rig["swordPart"]:
            sword_part = n
        k, c, mx = secondary.get(p["sprite"], (0, 0, 0))
        r, g, b = (int(round(v * 255)) for v in p["tint"])
        part_items.append(
            "PartDef { image: %d, bone: %d, order: %d, x: %s, y: %s, angle: %s, sx: %s, sy: %s, px: %s, py: %s, "
            "w: %s, h: %s, tint: %d, k: %s, c: %s, max_angle: %s }"
            % (img, bones.index(p["bone"]), p["order"], num(p["x"] * unit), num(p["y"] * unit), num(p["angle"]), num(p["sx"]),
               num(p["sy"]), num(p["px"]), num(p["py"]), num(p["w"] * unit), num(p["h"] * unit), (r << 16) | (g << 8) | b,
               num(k), num(c), num(mx)))

    poses = [p["name"] for p in anim["poses"]]
    pose_angle = []
    pose_root = []
    for p in anim["poses"]:
        by = {b["b"]: b["a"] for b in p["bones"]}
        pose_angle += [num(by[b]) for b in bones]
        pose_root.append("Point { x: %s, y: %s }" % (num(p["rx"]), num(p["ry"])))

    keys, clips = [], {}
    for c in anim["clips"]:
        first = len(keys)
        keys += ["KeyDef { t: %s, pose: %d }" % (num(k["t"]), poses.index(k["pose"])) for k in c["keys"]]
        clips[c["name"]] = "ClipDef { length: %s, loops: %s, first: %d, count: %d }" % (
            num(c["length"]), "true" if c["loop"] else "false", first, len(c["keys"]))
    clip_order = ["Idle", "Walk", "Hurt", "Stunned", "Death"]

    # Orden fijo de movimientos, el mismo que las constantes MOVE_* de rules.blood.
    move_order = ["SlashUp", "SlashDown", "Pierce", "SlashHorizontal", "Spin", "Overhead", "Uppercut", "Sweep",
                  "FireBolt", "FlamePillar", "FireWave", "BlazingSlash", "IceShard", "IceSpike", "FrostNova", "FrozenSlash",
                  "LightningBolt", "ThunderStrike", "StaticNova", "ThunderSlash"]
    by_move = {m["move"]: m for m in anim["moves"]}
    move_items = []
    for name in move_order:
        m = by_move[name]
        move_items.append("MoveAnimDef { windup: %d, strike: %d, trail: %s, lunge: %s, lean: %s, follow: %s }" % (
            poses.index(m["windup"]), poses.index(m["strike"]), num(m["trail"]), num(m["lunge"]), num(m["lean"]), num(m["follow"])))

    stances = {s["stance"]: poses.index(s["pose"]) for s in anim["stances"]}

    text = "pub const BONE_COUNT: u64 = %d\n" % len(bones)
    text += "pub const POSE_COUNT: u64 = %d\n" % len(poses)
    text += "pub const NECK_BONE: u64 = %d\n" % bones.index("neck")
    text += "pub const SWORD_PART: u64 = %d\n" % sword_part
    text += "pub const RIG_SCALE: f64 = %s\n" % num(rig["rigScale"])
    text += "pub const RIG_UNIT: f64 = %s\n" % num(unit)
    text += "pub const IDLE_A_POSE: u64 = %d\n\n" % poses.index("idle_a")
    text += array("BONES", "BoneDef", bone_items)
    text += array("PARTS", "PartDef", part_items)
    text += array("POSE_ANGLES", "f64", pose_angle)
    text += array("POSE_ROOTS", "Point", pose_root)
    text += array("KEYS", "KeyDef", keys)
    text += array("CLIPS", "ClipDef", [clips[n] for n in clip_order])
    text += array("MOVE_ANIMS", "MoveAnimDef", move_items)
    text += array("STANCE_POSES", "u64", [str(stances[s]) for s in ["High", "Mid", "Low", "Forward"]])
    write("data_rig.blood", text)

    # ---- personajes de fotogramas
    art = ""
    anims = ["Idle", "Walk", "Attack", "Attack2", "Die"]
    flips = []
    for who in ["Knight", "Princess"]:
        for a in anims:
            files = sorted(glob.glob(os.path.join(ASSETS, "Art/Characters", who, "%s-%s_*.png" % (who, a))))
            assert files, "faltan fotogramas de %s %s" % (who, a)
            first = len(images)
            for f in files:
                image(os.path.relpath(f, ASSETS).replace(os.sep, "/"))
            fps = 10 if a == "Idle" else 12
            loops = "true" if a in ("Idle", "Walk") else "false"
            flips.append("FlipDef { first: %d, count: %d, fps: %s, loops: %s }" % (first, len(files), num(fps), loops))
    art += array("FLIPS", "FlipDef", flips)

    layers = []
    for folder, names, factors, ppu in [
        ("Hills", ["sky", "clouds", "background_hills", "middle_part", "foreground"], [1, 0.9, 0.7, 0.45, 0], 144),
        ("Seaview", ["seaview_sky", "seaview_clouds", "seaview_hills", "seaview_sea", "seaview_foreground_empty"], [1, 0.9, 0.7, 0.45, 0], 216),
    ]:
        for name, factor in zip(names, factors):
            i = image("Art/Backgrounds/%s/%s.png" % (folder, name))
            layers.append("LayerDef { image: %d, factor: %s, width: %s, height: %s }" % (
                i, num(factor), num(images[i]["w"] / ppu), num(images[i]["h"] / ppu)))
    art += array("LAYERS", "LayerDef", layers)
    art += array("IMAGE_W", "f64", [num(i["w"]) for i in images])
    art += array("IMAGE_H", "f64", [num(i["h"]) for i in images])
    write("data_art.blood", art)

    with open(os.path.join(BLOOD, "web", "images.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(images, f, indent=0)

    # ---- dialogos
    text = ""
    for name in ["captain", "merchant"]:
        src = open(os.path.join(ASSETS, "Resources/Dialogue/%s.txt" % name), encoding="utf-8-sig").read().replace("\r", "")
        assert '"##' not in src
        text += 'pub const DIALOGUE_%s: str = r##"%s"##\n\n' % (name.upper(), src)
    write("data_dialogue.blood", text)
    print("%d imagenes, %d huesos, %d piezas, %d poses" % (len(images), len(bones), len(rig["parts"]), len(poses)))


if __name__ == "__main__":
    main()
