#!/usr/bin/env python3
"""Draws an attack made of keyframes without opening Unity: a sheet with its keys and a GIF.
   python tools/anya/preview_attack.py tools/anya/borradores/ataque_sencillo.json outdir
The file holds {"frames": [startup, active, recovery], "exit": pose, "poses": [...], "keys": [...]}, keys as in MoveKeyData (AnyaData.cs).
Same maths as AnyaRig (EvalKeyed, Travel)."""
import json
import math
import os
import sys
from PIL import Image, ImageDraw
import build_painted as BP
B = BP.B
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Anya/")
PH = {"Startup": 0, "Active": 1, "Recovery": 2}
EASE = {"in": lambda f: f * f, "out": lambda f: 1 - (1 - f) ** 2, "linear": lambda f: f}


class Attack:
    def __init__(self, src):
        self.r = json.load(open(D + "anya_rig.json")); an = json.load(open(D + "anya_anim.json"))
        flat = lambda p: dict({b["b"]: b["a"] for b in p["bones"]}, rx=p.get("rx", 0), ry=p.get("ry", 0))
        self.poses = {p["name"]: flat(p) for p in an["poses"]}
        base = B.Rig(self.r["bones"], self.r["parts"]); ground = BP.sole(base, self.poses["combat_idle_a"])
        for p in src["poses"]:
            q = dict(self.poses["combat_idle_a"], **{b["b"]: b["a"] for b in p["bones"]}, rx=p.get("rx", 0), ry=0)
            q["ry"] = ground - BP.sole(base, q); self.poses[p["name"]] = q
        self.frames = src["frames"]
        ks = [dict(k, pos=PH[k["phase"]] + k["t"]) for k in src["keys"]]
        self.k = [dict(pos=0, pose="combat_idle_a")] + ks + [dict(pos=3, pose=src["exit"], plant=ks[-1].get("plant"))]
        self.setup = {b["name"]: (b["x"], b["y"]) for b in self.r["bones"]}
        self.table = [0.0]; last = None
        for i in range(91):
            pose, bones, a, b, f = self.mix(3 * i / 90); foot = b.get("plant")
            x = B.Rig(bones, self.r["parts"]).fk(pose)[foot][0] if foot else 0
            if i: self.table.append(self.table[-1] - (x - last[1] if foot and last[0] == foot else 0))
            last = (foot, x)

    def joints(self, view):
        j = dict(self.setup); j.update({q["bone"]: (q["x"], q["y"]) for q in self.r["viewBones"] if q["view"] == view}); return j

    def mix(self, pos):
        i = 0
        while i < len(self.k) - 2 and pos >= self.k[i + 1]["pos"]: i += 1
        a, b = self.k[i], self.k[i + 1]; f = min(1, max(0, (pos - a["pos"]) / max(1e-6, b["pos"] - a["pos"])))
        f = EASE.get(b.get("ease"), lambda f: f * f * (3 - 2 * f))(f)
        p, q = self.poses[a["pose"]], self.poses[b["pose"]]
        turn = (lambda d: d) if b.get("raw") else (lambda d: (d + 180) % 360 - 180)
        pose = {n: p[n] + (q[n] - p[n] if n in ("rx", "ry") else turn(q[n] - p[n])) * f for n in p}
        ja, jb = self.joints(a.get("view")), self.joints(b.get("view"))
        bones = [dict(o, x=ja[o["name"]][0] + (jb[o["name"]][0] - ja[o["name"]][0]) * f, y=ja[o["name"]][1] + (jb[o["name"]][1] - ja[o["name"]][1]) * f) for o in self.r["bones"]]
        return pose, bones, a, b, f

    def draw(self, pos, size=(560, 400), x0=200):
        pose, bones, a, b, f = self.mix(pos); near = a if f < .5 else b; view = near.get("view", "")
        first = b is self.k[1]; face = (b if first else near).get("face", "")
        _, parts = BP.in_view(self.r, view, face if view != "back34" else "")
        blade = (a.get("blade") or 1) * (1 - f) + (b.get("blade") or 1) * f
        out = []
        for p in parts:
            if p["mode"] == "city": continue
            if not view and p["name"] == "cabeza" and face: p["sprite"] = "cabeza__" + face
            if near.get("armBehind") and p["bone"] in ("armN", "foreN", "handN"): p["order"] = 31 + min(8, max(0, (p["order"] - 230) // 10))
            if p["name"] == "sword":
                p["sy"] *= blade
                if near.get("tip"): p["sprite"] = "espada__z_" + near["tip"]
            out.append(p)
        t = pos / 3 * 90; n = min(89, int(t)); go = self.table[n] + (self.table[n + 1] - self.table[n]) * (t - n)
        im = Image.new("RGBA", size, (205, 205, 215, 255)); d = ImageDraw.Draw(im); y = size[1] - 30
        d.line([0, y, size[0], y], fill=(150, 150, 160, 255)); d.line([x0, y, x0, y + 12], fill=(200, 60, 60, 255), width=3)
        im.alpha_composite(B.render(B.Rig(bones, out), pose, size=size, origin=(int(x0 + go), y))); return im, go


if __name__ == "__main__":
    src, out = sys.argv[1], sys.argv[2]; os.makedirs(out, exist_ok=True); name = os.path.splitext(os.path.basename(src))[0]
    at = Attack(json.load(open(src)))
    cells = [at.draw(k["pos"])[0] for k in at.k]; sh = Image.new("RGB", (560 * 3, 400 * ((len(cells) + 2) // 3)), (205, 205, 215))
    for i, c in enumerate(cells):
        ImageDraw.Draw(c).text((8, 6), "inicio" if i == 0 else "salida" if i == len(cells) - 1 else "key %d" % i, fill=(0, 0, 0, 255)); sh.paste(c.convert("RGB"), (560 * (i % 3), 400 * (i // 3)))
    sh.save(os.path.join(out, name + ".png"))
    s, a, r = at.frames; seq = [i / s for i in range(s)] + [1 + i / a for i in range(a)] + [2 + i / r for i in range(r + 1)]
    gif = [at.draw(p)[0].convert("RGB") for p in seq]
    gif[0].save(os.path.join(out, name + ".gif"), save_all=True, append_images=gif[1:], duration=[400] + [60] * (len(gif) - 2) + [700], loop=0)
    print("ground covered (rig px):", round(at.table[-1], 1), "world units:", round(at.table[-1] * .006, 2))
