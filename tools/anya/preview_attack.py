#!/usr/bin/env python3
"""Draws an attack made of keyframes without opening Unity: a sheet with its keys and a GIF.
   python tools/anya/preview_attack.py tools/anya/ataques/ataque_sencillo.json outdir
   python tools/anya/preview_attack.py tools/anya/ataques/ataque_sencillo.json --install      puts it in the game (anya_anim.json)
The file holds {"move": name, "frames": [startup, active, recovery], "exit": pose, "poses": [...], "keys": [...]}, keys as in MoveKeyData
(AnyaData.cs). "after": {"move": name, "key": n} = it is drawn coming out of key n of that move, as in the combo. Same maths as AnyaRig (EvalKeyed, Travel). --install overwrites what was changed in Move Lab for that attack."""
import json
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
        self.poses = {p["name"]: BP.read_pose(p) for p in an["poses"]}
        base = B.Rig(self.r["bones"], self.r["parts"]); ground = BP.sole(base, self.poses["combat_idle_a"])
        self.own = []
        for p in src["poses"]:
            q = dict({n: a for n, a in self.poses["combat_idle_a"].items() if "." not in n}, **p["bones"]); q["rx"], q["ry"] = p.get("rx", 0), 0
            q["ry"] = ground - BP.sole(base, q) + p.get("lift", 0); self.poses[p["name"]] = q; self.own.append(p["name"])
        self.frames = src["frames"]
        ks = [dict(k, pos=PH[k["phase"]] + k["t"]) for k in src["keys"]]
        guard = an.get("guard", {}); first = dict(guard, pose="combat_idle_a"); after = src.get("after")
        if after: first = next(m for m in an["moves"] if m["move"] == after["move"])["keys"][after["key"] - 1]      # comes out of that key of the hit before
        self.k = [dict(first, pos=0)] + ks
        if ks[-1]["pos"] < 2.999: self.k.append(dict(guard, pos=3, pose=src["exit"], plant=ks[-1].get("plant")))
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
        pose = BP.blend(p, q, f, b.get("raw"))
        ja, jb = self.joints(a.get("view")), self.joints(b.get("view"))
        half = pos < (a["pos"] + b["pos"]) / 2; slide = lambda o, k: (ja if half else jb)[o["name"]][k] if o["parent"] == "spine" and o["name"] != "hips" else ja[o["name"]][k] + (jb[o["name"]][k] - ja[o["name"]][k]) * f
        bones = [dict(o, x=slide(o, 0), y=slide(o, 1)) for o in self.r["bones"]]     # shoulders and neck jump with the torso drawing
        return pose, bones, a, b, f

    def travel(self, pos):
        t = pos / 3 * 90; n = min(89, int(t)); return self.table[n] + (self.table[n + 1] - self.table[n]) * (t - n)

    def frame(self, pos):
        """pose, bones and parts to draw at one moment (0..3)"""
        pose, bones, a, b, f = self.mix(pos)
        near = a if pos < (a["pos"] + b["pos"]) / 2 else b            # drawings change halfway in time...
        blend = a if f < .5 else b                                    # ...the sword drawing halfway in the movement
        view = near.get("view") or "side"; head = near.get("headView") or view
        face = (b if b is self.k[1] else near).get("face", "")
        own = {v: {p["name"]: p for p in (BP.in_view(self.r, v)[1] if v != "side" else [dict(p) for p in self.r["parts"]])} for v in {view, head, "side"}}
        blade = (a.get("blade") or 1) * (1 - f) + (b.get("blade") or 1) * f; out = []
        for q in self.r["parts"]:
            v = head if q["bone"] == "neck" else "side" if q["name"] in near.get("sideParts", ()) else view; p = dict(own[v][q["name"]])
            if q["name"] == "mano_puno_lejos" and near.get("leftHand"): p = {x["name"]: x for x in BP.in_view(self.r, near["leftHand"])[1]}[q["name"]]
            if p["mode"] == "city": continue
            if p["name"] == "cabeza" and face and v != "back34": p["sprite"] += "__" + face
            if near.get("armBehind") and p["bone"] in ("armN", "foreN", "handN"): p["order"] = 31 + min(8, max(0, (p["order"] - 230) // 10))
            if near.get("headFront") and p["bone"] == "neck": p["order"] += 110
            if p["name"] == "sword":
                p["sy"] *= blade
                if blend.get("tip"): p["sprite"] = "espada__z_" + blend["tip"]
            out.append(p)
        return pose, bones, out

    def draw(self, pos, size=(620, 400), x0=200):
        pose, bones, parts = self.frame(pos)
        im = Image.new("RGBA", size, (205, 205, 215, 255)); d = ImageDraw.Draw(im); y = size[1] - 30
        d.line([0, y, size[0], y], fill=(150, 150, 160, 255)); d.line([x0, y, x0, y + 12], fill=(200, 60, 60, 255), width=3)
        im.alpha_composite(B.render(B.Rig(bones, parts), pose, size=size, origin=(int(x0 + self.travel(pos)), y))); return im


def install(src, at):
    f = D + "anya_anim.json"; an = json.load(open(f))
    move = next(m for m in an["moves"] if m["move"] == src["move"])
    stale = {k["pose"] for k in move.get("keys", [])} - {k["pose"] for m in an["moves"] if m is not move for k in m.get("keys") or []} - {p["name"] for p in an["poses"] if p["name"].startswith(BP.REBUILT)}
    an["poses"] = [p for p in an["poses"] if p["name"] not in at.own and p["name"] not in stale] + [
        BP.pose_json(n, at.poses[n]) for n in at.own]
    move["keys"] = src["keys"]; move.pop("swaps", None); move.update({k: src[k] for k in ("line", "trail") if k in src})
    with open(f, "w") as o: json.dump(an, o, indent=1)
    print("installed on", src["move"], "- its MoveData should use", src["frames"], "frames")


if __name__ == "__main__":
    src = json.load(open(sys.argv[1])); at = Attack(src)
    if sys.argv[2] == "--install": install(src, at); sys.exit()
    out = sys.argv[2]; os.makedirs(out, exist_ok=True); name = os.path.splitext(os.path.basename(sys.argv[1]))[0]
    cells = [at.draw(k["pos"]) for k in at.k]; W, H = cells[0].size; sh = Image.new("RGB", (W * 3, H * ((len(cells) + 2) // 3)), (205, 205, 215))
    for i, c in enumerate(cells):
        ImageDraw.Draw(c).text((8, 6), "inicio" if i == 0 else "key %d" % i if i <= len(src["keys"]) else "salida", fill=(0, 0, 0, 255)); sh.paste(c.convert("RGB"), (W * (i % 3), H * (i // 3)))
    sh.save(os.path.join(out, name + ".png"))
    s, a, r = at.frames; seq = [i / s for i in range(s)] + [1 + i / a for i in range(a)] + [2 + i / r for i in range(r + 1)]
    gif = [at.draw(p).convert("RGB") for p in seq]
    gif[0].save(os.path.join(out, name + ".gif"), save_all=True, append_images=gif[1:], duration=[400] + [60] * (len(gif) - 2) + [700], loop=0)
    print("ground covered (rig px):", round(at.table[-1], 1), "world units:", round(at.table[-1] * .006, 2))
