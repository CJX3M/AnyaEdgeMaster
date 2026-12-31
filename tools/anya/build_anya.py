"""
OLD PLACEHOLDER RIG: do not run it, it overwrites the painted rig (use build_painted.py, which imports the maths from here).

Builds the Anya rig + animation data for Unity from Spriter's Anya.scml (only used to learn how the character is assembled),
adds the extra parts (armor, skirt, belt, knee pads, sword), authors poses / clips / move animations, and renders preview sheets.

Outputs (written into the Unity project):
  Assets/Resources/Anya/anya_rig.json   bones + parts
  Assets/Resources/Anya/anya_anim.json  poses, clips (idle/walk/hurt/death), per-move animations
Run:  python tools/anya/build_anya.py [--preview]
Poses use ABSOLUTE bone angles in degrees (0 = forward/right, 90 = up, 180 = back, 270 = down), so they are easy to read and edit.
"""
import json, math, os, sys
import xml.etree.ElementTree as ET
from PIL import Image, ImageChops, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
WS = os.path.abspath(os.path.join(HERE, "..", ".."))
SCML = os.path.join(WS, ".ohmygame/local/attachments/f0c02326-8261-4c0b-b06b-e95e18f78139/files/Anya.scml")
PARTS_DIR = os.path.join(WS, "Assets/Resources/Anya/Parts")
SWORD = os.path.join(WS, "Assets/Resources/Anya/sword.png")
OUT_DIR = os.path.join(WS, "Assets/Resources/Anya")
PREVIEW = os.path.join(os.environ.get("TEMP", "."), "anya_preview")

UNIT = 0.01          # world units per rig pixel (sprites are imported at 100 pixels per unit)
RIG_SCALE = 0.6      # whole rig: ~300 px tall -> 1.8 world units

ROLE = {0: "spine", 14: "neck", 1: "armN", 2: "foreN", 3: "handN", 4: "armF", 5: "foreF", 6: "handF",
        7: "hips", 8: "thighN", 9: "shinN", 10: "footN", 11: "thighF", 12: "shinF", 13: "footF"}
BONE_ORDER = ["spine", "neck", "armN", "foreN", "handN", "armF", "foreF", "handF", "hips", "thighN", "shinN", "footN", "thighF", "shinF", "footF"]


# ------------------------------------------------------------------ SCML (learn the assembly)
def sp(e):
    g = lambda k, d: float(e.get(k, d))
    return dict(x=g("x", 0), y=g("y", 0), angle=g("angle", 0), sx=g("scale_x", 1), sy=g("scale_y", 1),
                px=e.get("pivot_x"), py=e.get("pivot_y"))


def rot(x, y, deg):
    r = math.radians(deg)
    return x * math.cos(r) - y * math.sin(r), x * math.sin(r) + y * math.cos(r)


def load_scml():
    root = ET.parse(SCML).getroot()
    files = {}
    for fd in root.findall("folder"):
        for f in fd.findall("file"):
            files[(int(fd.get("id")), int(f.get("id")))] = dict(
                name=os.path.splitext(f.get("name").split("/")[-1])[0], w=int(f.get("width")), h=int(f.get("height")),
                px=float(f.get("pivot_x", 0)), py=float(f.get("pivot_y", 1)))
    anim = root.find("entity").findall("animation")[0]            # "Idle": key 0 is the neutral assembly
    tls = anim.findall("timeline")
    mk = anim.find("mainline").findall("key")[0]
    lens = {oi.get("name"): float(oi.get("w")) for oi in root.find("entity").findall("obj_info")}

    bones, parts = {}, []
    for br in mk.findall("bone_ref"):
        i = int(br.get("id")); tl = tls[int(br.get("timeline"))]
        c = sp(tl.findall("key")[0][0])
        bones[ROLE[i]] = dict(name=ROLE[i], parent=ROLE[int(br.get("parent"))] if br.get("parent") is not None else "",
                              x=c["x"], y=c["y"], angle=c["angle"], length=lens.get(tl.get("name"), 40.0))
    for orf in mk.findall("object_ref"):
        tl = tls[int(orf.get("timeline"))]; c = tl.findall("key")[0][0]; s = sp(c)
        f = files[(int(c.get("folder")), int(c.get("file")))]
        bone = ROLE[int(orf.get("parent"))] if orf.get("parent") is not None else None
        if bone is None:
            # an object with no parent bone is stored in world coordinates: hang it on the spine bone instead
            sb = bones["spine"]
            lx, ly = rot(s["x"] - sb["x"], s["y"] - sb["y"], -sb["angle"])
            s["x"], s["y"], s["angle"] = lx, ly, (s["angle"] - sb["angle"]) % 360
            bone = "spine"
        parts.append(dict(name=f["name"], sprite=f["name"], bone=bone, order=int(orf.get("z_index")) * 10,
                          x=s["x"], y=s["y"], angle=s["angle"], sx=s["sx"], sy=s["sy"],
                          px=float(s["px"]) if s["px"] is not None else f["px"], py=float(s["py"]) if s["py"] is not None else f["py"],
                          w=f["w"], h=f["h"]))
    return bones, parts


# ------------------------------------------------------------------ forward kinematics (same maths as the Unity rig)
class Rig:
    def __init__(self, bones, parts):
        self.bones = {b["name"]: b for b in bones}
        self.order = [b["name"] for b in bones]
        self.parts = parts
        self.rest = self.rest_angles()

    def rest_angles(self):
        out = {}
        for n in self.order:
            b = self.bones[n]
            out[n] = (out[b["parent"]] if b["parent"] else 0.0) + b["angle"]
        return out

    def fk(self, pose):
        """pose: {'rx','ry', bone: abs angle}. Returns world (x, y, abs angle) per bone."""
        w = {}
        for n in self.order:
            b = self.bones[n]
            a = pose.get(n, self.rest[n])
            if b["parent"]:
                p = w[b["parent"]]
                dx, dy = rot(b["x"] + pose.get(n + ".x", 0.0), b["y"] + pose.get(n + ".y", 0.0), p[2])
                w[n] = (p[0] + dx, p[1] + dy, a)
            else:
                w[n] = (b["x"] + pose.get("rx", 0.0), b["y"] + pose.get("ry", 0.0), a)
        return w

    def part_world(self, part, w):
        bx, by, ba = w[part["bone"]]
        dx, dy = rot(part["x"], part["y"], ba)
        return bx + dx, by + dy, ba + part["angle"], part["sx"], part["sy"]

    def corners(self, part, w):
        x, y, ang, sx, sy = self.part_world(part, w)
        pw, ph = part["w"] * abs(sx), part["h"] * abs(sy)
        pxp = part["px"] * pw if sx >= 0 else (1 - part["px"]) * pw
        pyp = part["py"] * ph if sy >= 0 else (1 - part["py"]) * ph      # measured from the bottom
        pts = [(-pxp, -pyp), (pw - pxp, -pyp), (pw - pxp, ph - pyp), (-pxp, ph - pyp)]
        return [(x + rot(a, b, ang)[0], y + rot(a, b, ang)[1]) for a, b in pts]


def add_extras(bones, parts):
    """Armor, skirt, belt, knee pads and sword placed in WORLD rest coordinates (hips at y~177), then stored relative to a bone."""
    rig = Rig(list(bones.values()), parts)
    w = rig.fk({})

    def place(name, sprite, bone, wx, wy, wang, sx, sy, order, size, px=0.5, py=0.5):
        bx, by, ba = w[bone]
        lx, ly = rot(wx - bx, wy - by, -ba)
        return dict(name=name, sprite=sprite, bone=bone, order=order, x=lx, y=ly, angle=wang - ba, sx=sx, sy=sy,
                    px=px, py=py, w=size[0], h=size[1])

    ex = []
    ex.append(place("skirtBack", "_0011_Falta-abierta-trasero", "spine", -7, 142, 0, 0.42, 0.42, 15, (154, 150), 0.5, 0.5))
    ex.append(place("chestArmor", "_0012_Armadura", "spine", -3, 205, 0, 0.40, 0.40, 85, (145, 106)))
    ex.append(place("belt", "_0015_cinturon", "spine", -2, 171, 0, 0.42, 0.42, 205, (132, 14)))
    ex.append(place("skirtPanelF", "_0017_Falda-abierta-2-iqzuierda", "thighF", 12, 142, 0, 0.40, 0.40, 195, (36, 144)))
    ex.append(place("skirtPanelN", "_0016_Falda-Abierta-2-derecha-", "thighN", -12, 140, 0, 0.40, 0.40, 235, (111, 148)))
    ex.append(place("kneeF", "_0030_RodillraIzquierda", "shinF", 10, 78, 0, 0.40, 0.40, 185, (59, 68)))
    ex.append(place("kneeN", "_0021_RodilleraDerecha", "shinN", -19, 83, 0, 0.40, 0.40, 245, (64, 64)))
    # sword: grip pivot sits in the near hand; the blade follows the hand bone direction
    hb = w["handN"]
    ex.append(place("sword", "sword", "handN", hb[0] - 1, hb[1] - 2, hb[2], 0.34, 0.34, 305, (420, 141), 0.226, 0.539))
    return ex


# ------------------------------------------------------------------ poses
LEG_NEUTRAL = dict(thighN=268, shinN=268, footN=313, thighF=268, shinF=267, footF=348)
LEG_STANCE = dict(thighN=250, shinN=262, footN=305, thighF=292, shinF=266, footF=350)
LEG_LUNGE = dict(thighN=236, shinN=250, footN=298, thighF=314, shinF=258, footF=352)
LEG_CROUCH = dict(thighN=297, shinN=246, footN=313, thighF=302, shinF=243, footF=348)
LEG_RISE = dict(thighN=262, shinN=266, footN=300, thighF=282, shinF=270, footF=335)


def arm(n=None, f=None):
    d = {}
    if n: d.update(armN=n[0], foreN=n[1], handN=n[2])
    if f: d.update(armF=f[0], foreF=f[1], handF=f[2])
    return d


class Poses:
    def __init__(self, rig):
        self.rig = rig
        self.poses = {}
        w = rig.fk({})
        self.rest_min = self.min_y(w, "feet")

    def min_y(self, w, mode):
        ys = []
        for p in self.rig.parts:
            if mode == "feet" and p["bone"] not in ("footN", "footF", "shinN", "shinF"):
                continue
            ys += [c[1] for c in self.rig.corners(p, w)]
        return min(ys)

    def add(self, name, spine=84.5, neck=90, legs=LEG_NEUTRAL, rx=0.0, lift=0.0, ground="feet", **bones):
        pose = dict(self.rig.rest)
        pose.update(spine=spine, neck=neck)
        pose.update(legs)
        pose.update(bones)
        pose["rx"] = rx; pose["ry"] = 0.0
        w = self.rig.fk(pose)
        pose["ry"] = (self.rest_min if ground == "feet" else 0.0) - self.min_y(w, ground) + lift
        self.poses[name] = pose
        return name


def build_poses(rig):
    P = Poses(rig)
    add = P.add

    # --- stances (entry/exit of every sword move)
    add("stance_Mid", spine=84, neck=90, legs=LEG_STANCE, **arm((335, 355, 5), (250, 240, 235)))
    add("stance_High", spine=90, neck=92, legs=LEG_STANCE, **arm((105, 95, 100), (290, 300, 300)))
    add("stance_Low", spine=78, neck=85, legs=LEG_CROUCH, **arm((250, 235, 215), (300, 310, 310)))
    add("stance_Forward", spine=76, neck=84, legs=LEG_LUNGE, **arm((350, 356, 0), (230, 215, 210)))

    # --- sword moves: windup (end of startup) and strike (end of the active frames)
    add("slashUp_windup", spine=76, neck=84, legs=LEG_CROUCH, **arm((245, 225, 200), (300, 310, 310)))
    add("slashUp_strike", spine=92, neck=92, legs=LEG_STANCE, rx=6, **arm((20, 45, 65), (230, 220, 215)))
    add("slashDown_windup", spine=96, neck=94, legs=LEG_STANCE, **arm((110, 100, 105), (280, 290, 295)))
    add("slashDown_strike", spine=68, neck=80, legs=LEG_LUNGE, rx=8, **arm((330, 320, 315), (250, 262, 262)))
    add("pierce_windup", spine=82, neck=88, legs=LEG_CROUCH, **arm((238, 170, 2), (300, 300, 300)))
    add("pierce_strike", spine=70, neck=82, legs=LEG_LUNGE, rx=14, **arm((350, 357, 0), (228, 214, 208)))
    add("horizontal_windup", spine=92, neck=92, legs=LEG_STANCE, **arm((200, 190, 185), (270, 280, 285)))
    add("horizontal_strike", spine=76, neck=84, legs=LEG_LUNGE, rx=8, **arm((345, 5, 10), (240, 235, 235)))
    add("spin_windup", spine=90, neck=92, legs=LEG_CROUCH, **arm((190, 185, 180), (205, 195, 190)))
    add("spin_strike", spine=80, neck=86, legs=LEG_STANCE, rx=8, **arm((190 + 360, 185 + 360, 180 + 360), (205 + 360, 200 + 360, 195 + 360)))
    add("overhead_windup", spine=100, neck=96, legs=LEG_STANCE, **arm((95, 80, 88), (95, 90, 90)))
    add("overhead_strike", spine=60, neck=76, legs=LEG_LUNGE, rx=10, **arm((312, 302, 292), (300, 296, 290)))
    add("uppercut_windup", spine=72, neck=82, legs=LEG_CROUCH, **arm((255, 240, 225), (300, 305, 305)))
    add("uppercut_strike", spine=96, neck=94, legs=LEG_RISE, lift=12, rx=6, **arm((40, 70, 85), (235, 225, 220)))
    add("sweep_windup", spine=68, neck=80, legs=LEG_CROUCH, **arm((228, 212, 195), (300, 310, 312)))
    add("sweep_strike", spine=66, neck=78, legs=LEG_CROUCH, rx=10, **arm((340, 348, 352), (240, 232, 230)))

    # --- magic
    add("castFwd_windup", spine=88, neck=90, legs=LEG_STANCE, **arm((255, 215, 190), (270, 240, 225)))
    add("castFwd_strike", spine=78, neck=86, legs=LEG_STANCE, rx=6, **arm((350, 357, 0), (332, 352, 356)))
    add("castUp_windup", spine=86, neck=90, legs=LEG_CROUCH, **arm((270, 250, 240), (285, 270, 265)))
    add("castUp_strike", spine=94, neck=94, legs=LEG_RISE, lift=6, **arm((92, 92, 92), (100, 96, 95)))
    add("castLow_windup", spine=76, neck=84, legs=LEG_CROUCH, **arm((262, 255, 250), (285, 280, 280)))
    add("castLow_strike", spine=64, neck=78, legs=LEG_CROUCH, rx=8, **arm((308, 322, 330), (300, 312, 318)))
    add("castNova_windup", spine=94, neck=94, legs=LEG_STANCE, **arm((100, 98, 100), (110, 105, 105)))
    add("castNova_strike", spine=62, neck=78, legs=LEG_CROUCH, **arm((272, 270, 270), (272, 270, 268)))

    # --- locomotion keys
    add("idle_a", spine=84.5, neck=90, **arm((294, 318, 338), (280, 290, 290)))
    add("idle_b", spine=83.0, neck=91, **arm((292, 314, 333), (274, 286, 288)))
    walk = []
    for i, (th_n, sh_n, th_f, sh_f, ft_n, ft_f) in enumerate([
        (292, 288, 246, 236, 318, 335),     # near foot forward (contact)
        (270, 272, 300, 238, 313, 330),     # passing, far leg lifted
        (246, 236, 292, 288, 300, 342),     # far foot forward (contact)
        (300, 238, 270, 272, 330, 348)]):   # passing, near leg lifted
        legs = dict(thighN=th_n, shinN=sh_n, footN=ft_n, thighF=th_f, shinF=sh_f, footF=ft_f)
        swing = (th_n - 268) * -0.7
        add("walk_%d" % i, spine=80, neck=88, legs=legs,
            **arm((292 + swing * 0.15, 316 + swing * 0.1, 336), (278 - swing, 288 - swing, 288 - swing)))
        walk.append("walk_%d" % i)

    # --- reactions
    add("hurt_peak", spine=104, neck=106, legs=dict(thighN=252, shinN=262, footN=300, thighF=286, shinF=274, footF=345), rx=-6,
        **arm((228, 205, 195), (300, 315, 320)))
    add("stunned", spine=88, neck=76, legs=LEG_NEUTRAL, **arm((268, 274, 300), (285, 290, 290)))
    add("death_a", spine=108, neck=112, legs=dict(thighN=258, shinN=268, footN=305, thighF=282, shinF=272, footF=340), rx=-10,
        **arm((215, 190, 180), (330, 345, 350)))
    add("death_b", spine=140, neck=146, legs=dict(thighN=300, shinN=300, footN=330, thighF=315, shinF=310, footF=340), rx=-26, lift=22,
        ground="feet", **arm((190, 170, 165), (350, 10, 20)))
    add("death_end", spine=180, neck=184, legs=dict(thighN=356, shinN=352, footN=330, thighF=350, shinF=346, footF=335), rx=-44, ground="all",
        **arm((355, 350, 350), (340, 345, 345)))
    apply_directions(P.poses)
    return P.poses, walk



# ------------------------------------------------------------------ swing direction
# Angles are continuous numbers, so "from 105 to 315" is ambiguous (+210 or -150 degrees). Every move declares the direction its
# sword arm sweeps during the ACTIVE frames: "cw" (clockwise: top -> front -> down), "ccw" (counter-clockwise: back -> down -> front -> up)
# or "spin" (counter-clockwise plus a full extra turn). The strike pose is rewritten so a straight blend takes exactly that route.
SWORD_ARM = ("armN", "foreN", "handN")
SWING = {"slashUp": "ccw", "slashDown": "cw", "pierce": "ccw", "horizontal": "ccw", "spin": "spin", "overhead": "cw",
         "uppercut": "ccw", "sweep": "ccw", "castFwd": "ccw", "castUp": "ccw", "castLow": "ccw", "castNova": "cw"}


def wrap180(d):
    d = d % 360
    return d - 360 if d > 180 else d


def apply_directions(poses):
    for key, direction in SWING.items():
        w, st = poses[key + "_windup"], poses[key + "_strike"]
        for b in BONE_ORDER:
            delta = (st[b] - w[b]) % 360
            if b in SWORD_ARM:
                if direction == "ccw":
                    d = delta if delta <= 270 else delta - 360          # a near-full turn means "almost no movement": take the short way
                elif direction == "cw":
                    d = delta - 360 if delta > 0 else 0.0
                    if d < -270: d += 360
                else:
                    d = delta + 360
            else:
                d = wrap180(st[b] - w[b])          # every other bone takes the short way
            st[b] = w[b] + d


def lerp_angle(a, b, t): return a + wrap180(b - a) * t
def smooth(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)
def ease_out(t): t = max(0.0, min(1.0, t)); return 1 - (1 - t) * (1 - t)


def blend(p, q, t, raw=False):
    o = {}
    for k in p:
        o[k] = p[k] + (q[k] - p[k]) * t if (raw or k in ("rx", "ry")) else lerp_angle(p[k], q[k], t)
    return o


def move_timeline(poses, from_pose, windup, strike, exit_pose, S=6, A=3, R=12):
    """Same blending the game uses: startup (short way) -> active (straight, keeps the sweep direction) -> recovery (short way)."""
    out = []
    for f in range(S + A + R + 1):
        if f < S: p = blend(poses[from_pose], poses[windup], smooth(f / S))
        elif f < S + A: p = blend(poses[windup], poses[strike], ease_out((f - S) / A), raw=True)
        else: p = blend(poses[strike], poses[exit_pose], smooth((f - S - A) / R))
        out.append(p)
    return out, (S, A, R)


def sword_tip(rig, pose):
    w = rig.fk(pose)
    sw = [p for p in rig.parts if p["name"] == "sword"][0]
    x, y, ang, sx, sy = rig.part_world(sw, w)
    dx, dy = rot((1 - sw["px"]) * sw["w"] * abs(sx), 0, ang)
    return x + dx, y + dy


def build_anim(poses, walk):
    stance = {"High": "stance_High", "Mid": "stance_Mid", "Low": "stance_Low", "Forward": "stance_Forward"}
    moves = []

    # body feel per move: forward step on the strike, torso lean (degrees) and follow-through past the strike pose
    FEEL = {'SlashUp': (3, 6, 0.1), 'SlashDown': (3, 7, 0.12), 'Pierce': (6, 8, 0.06), 'SlashHorizontal': (3, 5, 0.12), 'Spin': (1, 3, 0.1), 'Overhead': (3, 9, 0.14), 'Uppercut': (3, 6, 0.12), 'Sweep': (3, 6, 0.12)}
    MAGIC_FEEL = (0.5, 3, 0.05)
    # sprite swaps (see SwapKey in AnyaData.cs); parts without an image for a view keep their front image
    SWAPS = {'SlashDown': [{'phase': 'Active', 't': 0.4, 'view': 'side'}, {'phase': 'Recovery', 't': 0.0, 'view': 'back'}, {'phase': 'Recovery', 't': 0.7, 'view': 'front'}]}

    def m(move, windup, strike, trail=1.0):
        lunge, lean, follow = FEEL.get(move, MAGIC_FEEL)
        d = dict(move=move, windup=windup, strike=strike, trail=trail, lunge=lunge, lean=lean, follow=follow)
        if move in SWAPS: d["swaps"] = SWAPS[move]
        moves.append(d)

    m("SlashUp", "slashUp_windup", "slashUp_strike")
    m("SlashDown", "slashDown_windup", "slashDown_strike")
    m("Pierce", "pierce_windup", "pierce_strike", 0.4)
    m("SlashHorizontal", "horizontal_windup", "horizontal_strike")
    m("Spin", "spin_windup", "spin_strike", 1.4)
    m("Overhead", "overhead_windup", "overhead_strike", 1.3)
    m("Uppercut", "uppercut_windup", "uppercut_strike")
    m("Sweep", "sweep_windup", "sweep_strike")
    for n in ("FireBolt", "IceShard", "LightningBolt"): m(n, "castFwd_windup", "castFwd_strike", 0.3)
    for n in ("FlamePillar", "IceSpike", "ThunderStrike"): m(n, "castUp_windup", "castUp_strike", 0.6)
    m("FireWave", "castLow_windup", "castLow_strike", 0.8)
    for n in ("FrostNova", "StaticNova"): m(n, "castNova_windup", "castNova_strike", 0.6)
    for n in ("BlazingSlash", "FrozenSlash", "ThunderSlash"): m(n, "slashDown_windup", "slashDown_strike", 1.2)

    def clip(name, length, loop, keys):
        return dict(name=name, length=length, loop=loop, keys=[dict(t=t, pose=p) for t, p in keys])

    clips = [
        clip("Idle", 1.6, True, [(0, "idle_a"), (0.8, "idle_b"), (1.6, "idle_a")]),
        clip("Walk", 0.6, True, [(0, walk[0]), (0.15, walk[1]), (0.3, walk[2]), (0.45, walk[3]), (0.6, walk[0])]),
        clip("Hurt", 0.4, False, [(0, "hurt_peak"), (0.12, "hurt_peak"), (0.4, "idle_a")]),
        clip("Stunned", 1.0, True, [(0, "stunned"), (0.5, "idle_b"), (1.0, "stunned")]),
        clip("Death", 1.1, False, [(0, "hurt_peak"), (0.18, "death_a"), (0.5, "death_b"), (1.1, "death_end")]),
    ]
    return dict(stances=[dict(stance=k, pose=v) for k, v in stance.items()],
                poses=[dict(name=n, rx=round(p["rx"], 2), ry=round(p["ry"], 2),
                            bones=[dict(b=b, a=round(p[b], 2)) for b in BONE_ORDER]) for n, p in poses.items()],
                clips=clips, moves=moves)


# ------------------------------------------------------------------ preview rendering
TINT = {"_0002_Cabello": (0.96, 0.62, 0.72), "_0003_Tiara": (0.95, 0.80, 0.40), "_0001_PerlaTiara": (0.72, 0.45, 0.92),
        "_0004_Cabeza": (1.0, 0.87, 0.77), "_0005_Mano-derecha": (1.0, 0.87, 0.77), "_0038_Mano-Izquierda": (1.0, 0.87, 0.77),
        "_0029_Cuerpo": (0.88, 0.92, 1.0), "_0027_Abdomen": (0.88, 0.92, 1.0), "_0028_caderas": (0.60, 0.42, 0.34),
        "_0006_Brazo-Derecho": (0.88, 0.92, 1.0), "_0039_Brazo-Izquierdo": (0.88, 0.92, 1.0),
        "_0007_AnteBrazo-Derecho": (0.78, 0.80, 0.88), "_0040_AnteBrazo-Izquierdo": (0.78, 0.80, 0.88),
        "_0023_MusloDerecho": (0.92, 0.80, 0.74), "_0033_Muslo-Izuiqerdo": (0.92, 0.80, 0.74),
        "_0022_Bota-Derecha": (0.55, 0.38, 0.30), "_0032_Bota-Izquierda": (0.55, 0.38, 0.30),
        "_0020_Pie-Derecho": (0.55, 0.38, 0.30), "_0031_Pie-Izquierdo": (0.55, 0.38, 0.30),
        "_0012_Armadura": (0.78, 0.80, 0.88), "_0015_cinturon": (0.55, 0.38, 0.30),
        "_0011_Falta-abierta-trasero": (0.88, 0.50, 0.60), "_0016_Falda-Abierta-2-derecha-": (0.95, 0.60, 0.68),
        "_0017_Falda-abierta-2-iqzuierda": (0.95, 0.60, 0.68), "_0021_RodilleraDerecha": (0.78, 0.80, 0.88),
        "_0030_RodillraIzquierda": (0.78, 0.80, 0.88), "sword": (1, 1, 1)}


def tinted(sprite_name, w, h):
    path = SWORD if sprite_name == "sword" else os.path.join(PARTS_DIR, sprite_name + ".png")
    im = Image.open(path).convert("RGBA")
    t = TINT.get(sprite_name, (1, 1, 1))
    tint_img = Image.new("RGBA", im.size, tuple(int(c * 255) for c in t) + (255,))
    return ImageChops.multiply(im, tint_img)


def render(rig, pose, size=(380, 440), origin=(190, 400), scale=1.0):
    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    w = rig.fk(pose)
    for p in sorted(rig.parts, key=lambda q: q["order"]):
        x, y, ang, sx, sy = rig.part_world(p, w)
        im = tinted(p["sprite"], p["w"], p["h"])
        pw, ph = max(1, int(round(p["w"] * abs(sx) * scale))), max(1, int(round(p["h"] * abs(sy) * scale)))
        im2 = im.resize((pw, ph), Image.LANCZOS)
        if sx < 0: im2 = im2.transpose(Image.FLIP_LEFT_RIGHT)
        if sy < 0: im2 = im2.transpose(Image.FLIP_TOP_BOTTOM)
        pxp = (p["px"] if sx >= 0 else 1 - p["px"]) * pw
        pyp = ((1 - p["py"]) if sy >= 0 else p["py"]) * ph
        R = int(math.hypot(max(pxp, pw - pxp), max(pyp, ph - pyp))) + 2
        pad = Image.new("RGBA", (2 * R, 2 * R), (0, 0, 0, 0))
        pad.alpha_composite(im2, (int(R - pxp), int(R - pyp)))
        r = pad.rotate(ang, resample=Image.BICUBIC)
        canvas.alpha_composite(r, (int(origin[0] + x * scale - R), int(origin[1] - y * scale - R)))
    return canvas


def sheet(rig, poses, names, fn, cols=6, cell=(300, 340), origin=(150, 318), label=True):
    rows = (len(names) + cols - 1) // cols
    sh = Image.new("RGBA", (cols * cell[0], rows * cell[1]), (205, 205, 215, 255))
    d = ImageDraw.Draw(sh)
    for i, n in enumerate(names):
        tile = render(rig, poses[n], size=cell, origin=origin)
        ox, oy = (i % cols) * cell[0], (i // cols) * cell[1]
        d.line([ox, oy + origin[1], ox + cell[0], oy + origin[1]], fill=(150, 150, 160, 255))   # ground
        sh.alpha_composite(tile, (ox, oy))
        if label: d.text((ox + 6, oy + 4), n, fill=(0, 0, 0, 255))
    os.makedirs(PREVIEW, exist_ok=True)
    path = os.path.join(PREVIEW, fn)
    sh.convert("RGB").save(path)
    return path



MOVE_SEQ = [  # move, windup/strike key, entry stance, exit stance
    ("SlashUp", "slashUp", "Low", "High"), ("SlashDown", "slashDown", "High", "Low"), ("Pierce", "pierce", "Low", "Forward"),
    ("SlashHorizontal", "horizontal", "Mid", "Mid"), ("Spin", "spin", "Mid", "Mid"), ("Overhead", "overhead", "High", "Low"),
    ("Uppercut", "uppercut", "Low", "High"), ("Sweep", "sweep", "Low", "Mid"),
    ("FireBolt (cast)", "castFwd", "Mid", "Mid"), ("FlamePillar (cast up)", "castUp", "Mid", "Mid"),
    ("FireWave (cast low)", "castLow", "Mid", "Mid"), ("FrostNova (nova)", "castNova", "Mid", "Mid")]


def sequence_sheet(rig, poses, group, fn):
    frames_idx = [0, 3, 6, 7, 8, 9, 12, 15, 21]
    cell = (236, 330); org = (118, 292); sc = 0.62
    sh = Image.new("RGBA", (cell[0] * (len(frames_idx) + 1), cell[1] * len(group)), (205, 205, 215, 255))
    d = ImageDraw.Draw(sh)
    for row, (label, key, ent, ex) in enumerate(group):
        seq, (S, A, R) = move_timeline(poses, "stance_" + ent, key + "_windup", key + "_strike", "stance_" + ex)
        for col, f in enumerate(frames_idx):
            f = min(f, len(seq) - 1)
            ox, oy = col * cell[0], row * cell[1]
            d.line([ox, oy + org[1], ox + cell[0], oy + org[1]], fill=(150, 150, 160, 255))
            sh.alpha_composite(render(rig, seq[f], size=cell, origin=org, scale=sc), (ox, oy))
            phase = "startup" if f < S else "ACTIVE" if f < S + A else "recovery"
            col_t = (60, 90, 200) if f < S else (200, 40, 40) if f < S + A else (40, 130, 70)
            d.text((ox + 6, oy + 4), "f%d %s" % (f, phase), fill=col_t + (255,))
            if col == 0: d.text((ox + 6, oy + 18), label, fill=(0, 0, 0, 255))
        # sword-tip path over the whole move: blue startup, red active, green recovery, arrow = direction of the swing
        ox, oy = len(frames_idx) * cell[0], row * cell[1]
        sh.alpha_composite(render(rig, seq[0], size=cell, origin=org, scale=sc * 0.8).point(lambda v: v // 2 if False else v), (ox, oy)) if False else None
        ghost = render(rig, seq[S], size=cell, origin=org, scale=sc)
        ghost.putalpha(ghost.getchannel("A").point(lambda v: int(v * 0.35)))
        sh.alpha_composite(ghost, (ox, oy))
        pts = [sword_tip(rig, p) for p in seq]
        px = [(ox + org[0] + x * sc, oy + org[1] - y * sc) for x, y in pts]
        for i in range(len(px) - 1):
            col_l = (60, 90, 200) if i < S else (220, 40, 40) if i < S + A else (40, 150, 80)
            d.line([px[i], px[i + 1]], fill=col_l + (255,), width=3)
        for i, q in enumerate(px):
            r = 3
            d.ellipse([q[0] - r, q[1] - r, q[0] + r, q[1] + r], fill=(30, 30, 30, 255))
        a0, a1 = px[S], px[S + A]
        ang = math.atan2(a1[1] - a0[1], a1[0] - a0[0])
        for da in (2.6, -2.6):
            d.line([a1, (a1[0] + 12 * math.cos(ang + da), a1[1] + 12 * math.sin(ang + da))], fill=(220, 40, 40, 255), width=3)
        d.text((ox + 6, oy + 4), "sword tip path", fill=(0, 0, 0, 255))
    os.makedirs(PREVIEW, exist_ok=True)
    path = os.path.join(PREVIEW, fn)
    sh.convert("RGB").save(path)
    return path


def main():
    bones_d, parts = load_scml()
    extras = add_extras(bones_d, parts)
    all_parts = parts + extras
    bones = [bones_d[n] for n in BONE_ORDER]
    rig = Rig(bones, all_parts)
    poses, walk = build_poses(rig)
    anim = build_anim(poses, walk)

    tints = {p["name"]: TINT.get(p["sprite"], (1, 1, 1)) for p in all_parts}
    rig_json = dict(unit=UNIT, rigScale=RIG_SCALE, swordPart="sword",
                    bones=[dict(name=b["name"], parent=b["parent"], x=round(b["x"], 3), y=round(b["y"], 3),
                                angle=round(b["angle"], 3), length=round(b["length"], 2)) for b in bones],
                    parts=[dict(name=p["name"], sprite=p["sprite"], bone=p["bone"], order=p["order"], x=round(p["x"], 3), y=round(p["y"], 3),
                                angle=round(p["angle"], 3), sx=round(p["sx"], 4), sy=round(p["sy"], 4), px=round(p["px"], 4), py=round(p["py"], 4),
                                w=p["w"], h=p["h"], tint=list(tints[p["name"]])) for p in all_parts])
    os.makedirs(OUT_DIR, exist_ok=True)
    with open(os.path.join(OUT_DIR, "anya_rig.json"), "w", encoding="utf-8") as f: json.dump(rig_json, f, indent=1)
    with open(os.path.join(OUT_DIR, "anya_anim.json"), "w", encoding="utf-8") as f: json.dump(anim, f, indent=1)
    print("wrote rig (%d bones, %d parts) and anim (%d poses, %d clips, %d moves)" % (len(bones), len(all_parts), len(poses), len(anim["clips"]), len(anim["moves"])))

    if "--preview" in sys.argv:
        rest = dict(rig.rest); rest["rx"] = 0; rest["ry"] = 0
        poses["rest"] = rest
        print(sheet(rig, poses, ["rest", "idle_a", "stance_Mid", "stance_High", "stance_Low", "stance_Forward"], "stances.png"))
        print(sheet(rig, poses, walk + ["hurt_peak", "stunned", "death_a", "death_b", "death_end"], "locomotion.png"))
        mv = [n for n in poses if n.endswith("_windup") or n.endswith("_strike")]
        print(sheet(rig, poses, mv, "moves.png", cols=8))
    if "--sequences" in sys.argv:
        print(sequence_sheet(rig, poses, MOVE_SEQ[0:4], "seq_sword_1.png"))
        print(sequence_sheet(rig, poses, MOVE_SEQ[4:8], "seq_sword_2.png"))
        print(sequence_sheet(rig, poses, MOVE_SEQ[8:12], "seq_magic.png"))


if __name__ == "__main__":
    main()
