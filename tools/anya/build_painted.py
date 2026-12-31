"""
Builds the rig + animation data for Anya's PAINTED art (side view, facing right) and writes
  Assets/Resources/Anya/anya_rig.json   bones + parts + views
  Assets/Resources/Anya/anya_anim.json  the existing sword / magic poses, re-grounded for the new body, plus the city and combat clips
Run:  python tools/anya/build_painted.py [--preview out_dir]        (needs Pillow)

The sword and magic poses are read from the current anya_anim.json, so poses edited in the Move Lab are kept.
The city / combat clips and the rig itself are always rebuilt from the tables below.
Angles in the JSON are ABSOLUTE degrees: 0 = forward, 90 = up, 180 = back, 270 = down.
The city / combat functions below use screen degrees instead (90 = down); they are converted at the end.
"""
import json, math, os, sys
from PIL import Image
import build_anya as B

K = 0.47                    # reference-sheet pixels -> rig pixels (keeps Anya as tall as the old placeholder)
HIP = 345.0                 # reference y of the waist
FLAT = {"N": 313.0, "F": 348.0}   # foot bone angle at which each sole lies flat (same convention as the old poses)
PARTS = B.PARTS_DIR
FAR = [0.89, 0.79, 0.80]    # tint of the limbs on the far side

# image: (scale, pivot px, tip px) measured in the PNG from its top-left corner. Pivot = joint; tip = next joint.
IMG = {
    "torso": (0.78, (54, 195), (40, 8)),
    "cabeza": (0.89, (80, 163), None),
    "cabello_frente": (0.89, (80, 163), None),
    "cabello_atras": (0.89, (80, 163), None),
    "tiara": (0.89, (80, 163), None),
    "brazo_cerca": (0.8, (20, 20), (71, 146)),
    "brazo_lejos": (0.8, (21, 20), (66, 147)),
    "antebrazo_cerca": (0.86, (20, 31), (45, 96)),
    "antebrazo_lejos": (0.86, (20, 33), (46, 95)),
    "mano_agarre_cerca": (.7, (28, 8), (30, 57)),
    "mano_puno_lejos": (.7, (20, 10), (37, 54)),
    "mano_abierta_cerca": (.7, (19, 11), (46, 70)),
    "mano_abierta_lejos": (.7, (17, 13), (45, 71)),
    "muslo_cerca": (0.93, (39, 23), (38, 163)),
    "muslo_lejos": (0.93, (35, 23), (34, 163)),
    "bota_cerca": (0.82, (42, 16), (47, 154)),
    "bota_lejos": (0.82, (40, 16), (45, 154)),
    "pie_cerca": (0.82, (32, 9), None),
    "pie_lejos": (0.82, (31, 9), None),
    "rodillera_cerca": (0.85, (21, 28), None),
    "rodillera_lejos": (0.85, (19, 28), None),
    "falda": (0.6, (88, 16), None),
    "sobrefalda_cerca": (0.73, (123, 7), None),
    "sobrefalda_lejos": (0.73, (35, 15), None),
    "cinturon": (0.7, (86, 36), None),
    "espada": (0.62, (56, 78), (56, 443)),
    "vaina_con_espada": (.62, (53, 117), (53, 465)), "vaina_vacia": (.62, (53, 117), (53, 465)),
    "hombrera": (1, (4, 4), None),      # shoulder plate: an empty image, except in the views that draw it apart from the torso or the arm
}
HAIR_PIVOT = (85, 50)

# Other views: <image>__<view>.png. part: (scale or (x scale, y scale), pivot px, tip px, offset from the joint in reference px
# with y up; None = where the side image sits). Parts that are missing here keep their side image.
VIEWS = {"front34": {
    "torso": (.78, (72, 192), (64, 12), None),
    "cabeza": (.89, (48, 138), None, None),
    "cabello_frente": (.89, (83, 152), None, None),
    "cabello_atras": (.9, (80, 20), None, (-1, 122)),
    "tiara": (.78, (45, 50), None, (3, 115)),
    "antebrazo_cerca": (.86, (20, 30), (47, 95), None),
    "mano_abierta_cerca": (.7, (28, 8), (28, 70), None),
    "mano_agarre_cerca": (.7, (28, 8), (30, 57), None),
    "mano_puno_lejos": (.7, (19, 8), (26, 55), None),
    "antebrazo_lejos": (.86, (20, 32), (45, 96), None),
    "mano_abierta_lejos": (.7, (34, 8), (34, 69), None),
    "brazo_lejos": (.8, (26, 31), (71, 157), None),
    "muslo_cerca": (.93, (38, 26), (34, 166), None),
    "muslo_lejos": (.93, (36, 25), (36, 165), None),
    "bota_cerca": (.84, (47, 20), (43, 155), None),
    "bota_lejos": (.84, (41, 20), (41, 155), None),
    "pie_cerca": (.82, (24, 8), None, None),
    "pie_lejos": (.82, (21, 8), None, None),
    "rodillera_cerca": (.85, (26, 30), None, (2, 2)),
    "rodillera_lejos": (.85, (26, 31), None, (2, 2)),
    "falda": (.72, (97, 16), None, (0, 0)),
    "cinturon": (.8, (89, 36), None, (1, 1)),
    "sobrefalda_cerca": ((.66, .73), (79, 7), None, (-33, -2)),
    "sobrefalda_lejos": ((.66, .73), (92, 13), None, (2, -2)),
}, "back34": {     # cabello_frente is an empty image: the fringe cannot be seen from behind
    "torso": (.65, (117, 226), (110, 16), None),
    "hombrera": (.65, (117, 212), (110, 2), None),        # cut from the torso image (14 px lower), to go over the arm
    "cabeza": (.89, (47, 112), None, None),
    "cabello_frente": (.0, (4, 4), None, (0, 0)),
    "cabello_atras": (.93, (80, 20), None, (0, 119)),
    "tiara": (.78, (45, 50), None, (1, 113)),
    "brazo_lejos": (.8, (68, 21), (23, 147), None),
    "mano_abierta_cerca": (.7, (52, 11), (28, 69), None),
    "mano_abierta_lejos": (.7, (17, 13), (45, 71), None),
    "mano_agarre_cerca": (.7, (31, 9), (24, 57), None),
    "mano_puno_lejos": (.7, (31, 8), (29, 55), None),
    "muslo_cerca": (.93, (35, 26), (37, 166), None),
    "muslo_lejos": (.93, (36, 26), (38, 166), None),
    "bota_cerca": (.84, (40, 17), (41, 152), None),
    "bota_lejos": (.84, (40, 17), (42, 152), None),
    "pie_cerca": (.84, (24, 6), None, None),
    "pie_lejos": (.84, (22, 6), None, None),
    "rodillera_cerca": (.85, (25, 30), None, (0, 2)),
    "rodillera_lejos": (.85, (25, 30), None, (0, 2)),
    "falda": (.72, (95, 16), None, (-1, 0)),
    "cinturon": (.8, (81, 36), None, (-1, 1)),
    "sobrefalda_cerca": ((.8, .72), (3, 12), None, (-1, 3)),
    "sobrefalda_lejos": ((.8, .72), (122, 12), None, (-1, 3)),
}, "palma": {      # not a view of the body: the sword arm turned over (mirrored, palm showing), for when the blade points back
    "brazo_cerca": (.8, (70, 20), (19, 146), None),
    "antebrazo_cerca": (.86, (59, 31), (34, 96), None),
    "mano_agarre_cerca": (.7, (43, 11), (26, 58), None),
}, "conjuro": {    # the left hand open, seen from the thumb side: fingers up = palm forward, fingers forward = palm down
    "mano_puno_lejos": (.7, (18, 9), (30, 70), None),
}}
# joints that move when the TORSO shows that view: offset from the parent joint, reference px with y up
VIEW_JOINTS = {"front34": {"neck": (5, 139), "armN": (-42, 110), "armF": (43, 108), "thighN": (-18, -38), "thighF": (17, -38)},
               "back34": {"neck": (-8, 136), "armN": (31, 107), "armF": (-46, 106), "thighN": (15, -38), "thighF": (-19, -38)}, "palma": {}, "conjuro": {}}
# draw order in that view: put these parts just after (in front of) another one
VIEW_ORDER = {"front34": {"cabello_atras": ("sobrefalda_cerca", 1), "brazo_lejos": ("torso", -1),    # arm and shoulder plate (one image) under the torso
                          "antebrazo_lejos": ("cinturon", 3),
                          "mano_abierta_lejos": ("cinturon", 2), "mano_puno_lejos": ("cinturon", 2)},
              "back34": {"cabeza": ("torso", -5), "tiara": ("torso", -6), "sobrefalda_lejos": ("falda", 1), "sobrefalda_cerca": ("falda", 2),
                         # seen from behind, the kneepads are on the far side of the legs and the left arm crosses over the back
                         "rodillera_cerca": ("pie_cerca", -5), "rodillera_lejos": ("pie_lejos", -5), "brazo_lejos": ("cinturon", 1),
                         "hombrera": ("cinturon", 2), "mano_abierta_lejos": ("cinturon", 3), "mano_puno_lejos": ("cinturon", 3), "antebrazo_lejos": ("cinturon", 4)}, "palma": {},
              "conjuro": {"mano_puno_lejos": ("cinturon", 2)}}


def seg(n):
    s, p, t = IMG[n]
    return math.hypot(t[0] - p[0], t[1] - p[1]) * s


# ------------------------------------------------------------------ city / combat motion (screen degrees, reference px)
L1, L2 = seg("muslo_cerca"), seg("bota_cerca")
ANKLE_Y = 38 + L1 + L2      # ankle below the waist when standing straight


def S(f, k=1, o=0.0): return math.sin(2 * math.pi * (f * k + o))


def leg(hx, y, foot):
    """two-bone IK: hip x offset, body drop, (foot x, foot lift, foot pitch) -> thigh, shin, pitch"""
    h = (hx, y + 38); a = (foot[0], ANKLE_Y - foot[1])
    d = min(math.dist(h, a), L1 + L2 - 0.5)
    t = math.degrees(math.atan2(a[1] - h[1], a[0] - h[0])) - math.degrees(math.acos((L1 * L1 + d * d - L2 * L2) / (2 * L1 * d)))
    k = (h[0] + L1 * math.cos(math.radians(t)), h[1] + L1 * math.sin(math.radians(t)))
    return t, math.degrees(math.atan2(a[1] - k[1], a[0] - k[0])), foot[2]


CITY_A, CITY_T = 90, .56    # half step (reference px) and share of the cycle each foot is on the ground
# "off" of a motion: how far a joint leaves its place, (forward, up) in reference px. Shoulders and hips turning against each other are
# drawn this way: in a side view a turn of the chest is one shoulder going forward and the other one back.


def city_walk(f):
    """near foot lands at f = .25 and far foot at .75; weight down just after that, body highest when the legs cross. Everything that
    hangs from something else (neck, forearm, hand) arrives a little later than what carries it."""
    A, T = CITY_A, CITY_T

    def foot(o, c):
        g = (f - o) % 1
        if g < T:
            u = g / T; e = max(0, (u - .72) / .28)
            return c + A - 2 * A * u, 12 * e * e, -11 * max(0, 1 - u / .18) + 20 * e * e
        u = (g - T) / (1 - T); m = u * u * (3 - 2 * u)
        back = .8 * (1 - T) / T * u * (1 - u) * (1 - 2 * u)       # it leaves and meets the ground already moving at the pace of the ground
        return c - A + 2 * A * (m - back), 12 * (1 - u) ** 2 + 20 * math.sin(math.pi * u), 20 * (1 - m) - 11 * m
    s, turn = S(f), S(f, 1, -.03); low = lambda late: -math.cos(4 * math.pi * (f - .04 - late))      # low: 1 = weight down
    tilt = 2.5 * math.cos(2 * math.pi * (f - .53))                                                  # the hip over the standing leg is higher
    return dict(y=18 + 11 * low(0), torso=-85 + 2.6 * low(.03), head=-1 - 3 * low(.08),
                an=97 + 24 * s, fn=70 + 24 * S(f, 1, -.07), af=92 - 26 * s, ff=66 - 31 * S(f, 1, -.07), hf=70 - 38 * S(f, 1, -.13), sw=60,
                F=foot(.75, 8), N=foot(.25, -4),
                off=dict(armN=(-6 * turn if turn < 0 else -2 * turn, -2 * low(.05)), armF=(10 * turn, -2 * low(.05)), neck=(1.5 * low(.06), -1.5 * low(.07)), thighN=(6 * turn, tilt), thighF=(-6 * turn, -tilt)))


def city_idle(f):
    """calm breathing, with the weight resting a little more on one leg and then on the other"""
    b, l, w = S(f, 2), S(f, 2, -.09), S(f)
    return dict(y=2 + .8 * b, x=3 * w, torso=-88 + .7 * b - .7 * w, head=-.8 * l + 1.2 * S(f, 1, -.1), an=99 + 1.5 * l, fn=80 + 2.5 * S(f, 2, -.16), af=92 + l, ff=74 + 2 * S(f, 2, -.16), hf=78 + 3 * S(f, 2, -.22),
                sw=60, F=(10, 0, 0), N=(-8, 0, 0), off=dict(armN=(0, 1.6 * l), armF=(0, 1.6 * l), neck=(0, 1.1 * l)))


# On guard she shows the 3/4 front of Carlos's sketch, the same pose in which the basic attack ends (sencillo_5).
GUARD_KEY = dict(view="front34", headView="side", sideParts=["muslo_lejos", "rodillera_lejos", "bota_lejos", "pie_lejos"])
GUARD = dict(torso=-88, head=0, an=110, fn=37, sw=-50, af=51, ff=-18, hf=-25, y=27, hipN=-18, hipF=17)
GUARD_N, GUARD_F = -68, 103     # where the feet stand


def combat_idle(f):
    """light on her feet: she sinks and rises, the shoulders breathe and the sword follows late"""
    b, l, h, w = S(f), S(f, 1, -.1), S(f, 1, -.2), S(f, 1, .25)
    d = dict(GUARD, x=2.5 * w, F=(GUARD_F, 0, 0), N=(GUARD_N, 0, 0), off=dict(armN=(0, -2 * l), armF=(0, -2 * l), neck=(0, -1.2 * l)))
    for k, v in dict(y=4 * b, torso=1.3 * b, head=-1.5 * l, an=2 * l, fn=4 * l, sw=5 * h, af=-2 * l, ff=4 * l, hf=5 * h).items(): d[k] += v
    return d


def combat_walk(f):
    """guard steps: front foot, then back foot, sinking on each landing"""
    A, air = 56, .42

    def foot(x, o):
        g = (f - o) % 1
        if g < air:
            u = g / air; e = u * u * (3 - 2 * u)
            return x - A / 2 + A * e, 15 * math.sin(math.pi * u), -10 * math.sin(math.pi * u) * math.cos(math.pi * u)
        return x + A / 2 - A * (g - air) / (1 - air), 0, 0
    low = lambda late: math.cos(4 * math.pi * (f - .48 - late)); w, turn = S(f), S(f, 1, -.05)
    d = dict(GUARD, x=4 * w, F=foot(GUARD_F, 0), N=foot(GUARD_N, .5),
             off=dict(armN=(-5 * turn, -2 * low(.06)), armF=(5 * turn, -2 * low(.06)), neck=(1.5 * low(.05), -1.5 * low(.08)), thighN=(-4 * turn, 0), thighF=(4 * turn, 0)))
    for k, v in dict(y=3 + 7 * low(0), torso=5 + 2 * low(.03), head=-2.5 * low(.09), an=5 * low(.07) + 4 * turn, fn=6 * low(.11) + 4 * turn, sw=8 * low(.15), af=-4 * low(.07) + 4 * turn, ff=6 * low(.11),
                     hf=7 * low(.15)).items(): d[k] += v
    return d


RUN_A, RUN_T = 116, .23     # half of what a foot covers on the ground, and share of the cycle it is there: in between she flies


def combat_run(f):
    """near foot lands at f = .25, far foot at .75. Contact, weight down (+.07), push off (+.2), and in the air the legs cross.
    The sword trails behind; the free arm does the work of both."""
    A, T, c = RUN_A, RUN_T, -16

    def foot(o):
        g = (f - o) % 1
        if g < T:
            u = g / T; e = max(0, (u - .45) / .55)
            return c + A - 2 * A * u, 26 * e * e, -8 * max(0, 1 - u / .3) + 42 * e * e
        u = (g - T) / (1 - T); m = u * u * (3 - 2 * u); back = .55 * (1 - T) / T * u * (1 - u) * (1 - 2 * u) * (1 - .7 * math.sin(math.pi * u))
        fold = math.sin(math.pi * u ** .72)
        return c - A + 2 * A * (m - back * .35), 26 * (1 - u) ** 3 + 92 * fold ** 1.3, 42 * (1 - u) ** 2 + 38 * fold * (1 - u) - 8 * u * u
    s, turn = S(f), S(f, 1, -.03); low = lambda late: math.cos(4 * math.pi * (f - .33 - late))
    return dict(y=33 + 14 * low(0), torso=-62.5 + 3 * low(.03), head=-3.9 - 3 * low(.08), an=134.5 + 13 * s, fn=112.5 + 16 * S(f, 1, -.07), sw=-175.5 - 7 * low(.12) + 4 * S(f, 1, -.12),
                af=86 - 52 * s, ff=2 - 50 * S(f, 1, -.05), hf=-4 - 52 * S(f, 1, -.08), F=foot(.75), N=foot(.25),
                off=dict(armN=(-6 * turn if turn < 0 else -3 * turn, -2 * low(.05)), armF=(11 * turn, -2 * low(.05)), neck=(1.5 * low(.06), -2 * low(.07)), thighN=(7 * turn, 0), thighF=(-7 * turn, 0)))


# ---- magic: the LEFT hand casts it and the sword hand stays low. Only the fire, ice and lightning slashes are done with the sword (SWORD_MAGIC).
# Two poses per gesture, as changes to the guard: gather (the hand closes on the power) and release (open hand, where the effect comes out).
# The feet do not move, the body does: x = weight forward, y = crouch.
LOW_SWORD = dict(an=122, fn=70, sw=28)
MAGIC = {
    "empuje": (dict(LOW_SWORD, x=-14, y=36, torso=-94, head=-3, af=118, ff=-28, hf=-60), dict(LOW_SWORD, x=22, y=34, torso=-77, head=3, an=132, fn=84, af=6, ff=-6, hf=-78)),
    "alzar": (dict(LOW_SWORD, x=2, y=52, torso=-78, head=8, af=82, ff=38, hf=20), dict(LOW_SWORD, x=6, y=14, torso=-95, head=-8, an=128, fn=88, af=-38, ff=-66, hf=-92)),
    "barrer": (dict(LOW_SWORD, x=-10, y=42, torso=-88, head=2, af=130, ff=62, hf=30), dict(LOW_SWORD, x=20, y=74, torso=-62, head=10, an=138, fn=95, af=60, ff=34, hf=-44)),
    "suelo": (dict(LOW_SWORD, x=-4, y=16, torso=-95, head=-4, af=-30, ff=-84, hf=-95), dict(LOW_SWORD, x=16, y=84, torso=-56, head=14, an=138, fn=100, af=62, ff=62, hf=8)),
}
MAGIC_MOVES = dict(FireBolt="empuje", IceShard="empuje", LightningBolt="empuje", FlamePillar="alzar", IceSpike="alzar", ThunderStrike="alzar",
                   FireWave="barrer", FrostNova="suelo", StaticNova="suelo")
SWORD_MAGIC = ("BlazingSlash", "FrozenSlash", "ThunderSlash")       # the swing of the basic attack (ThunderSlash until it gets its own)


def magic_pose(q): return to_pose({**GUARD, "F": (GUARD_F, 0, 0), "N": (GUARD_N, 0, 0), **q})


def magic_keys(g):
    k = lambda phase, t, pose, face, hand="", **o: dict(GUARD_KEY, phase=phase, t=t, pose=pose, face=face, leftHand=hand, **o)
    a, b = "magia_%s_a" % g, "magia_%s_b" % g
    return [k("Startup", .6, a, "esfuerzo"), k("Startup", 1, b, "grito", "conjuro", ease="in"), k("Active", 1, b, "grito", "conjuro"),
            k("Recovery", .3, b, "esfuerzo", "conjuro"), k("Recovery", 1, "combat_idle_a", "")]


def to_pose(q):
    """motion parameters -> absolute bone angles of the JSON"""
    off = q.get("off", {}); hip = lambda b, x: (x + q.get("x", 0) + off.get(b, (0, 0))[0], q["y"] - off.get(b, (0, 0))[1])
    tN, sN, pN = leg(*hip("thighN", q.get("hipN", -4)), q["N"]); tF, sF, pF = leg(*hip("thighF", q.get("hipF", 8)), q["F"])
    lean = q["torso"] + 88
    a = dict(spine=-q["torso"], neck=90 - (lean * .4 + q["head"]), armN=-q["an"], foreN=-q["fn"], handN=-q["sw"], armF=-q["af"], foreF=-q["ff"], handF=-q["hf"],
             hips=269.42, thighN=-tN, shinN=-sN, footN=FLAT["N"] - pN, thighF=-tF, shinF=-sF, footF=FLAT["F"] - pF)
    p = {b: v % 360 for b, v in a.items()}
    p["rx"] = q.get("x", 0) * K; p["ry"] = -q["y"] * K
    for b, (x, y) in off.items(): p[b + ".x"], p[b + ".y"] = B.rot(x * K, y * K, -a["hips" if b.startswith("thigh") else "spine"])
    return p


def blend(p, q, f, raw=False):
    """pose between two poses; raw = turn by the numbers as written instead of the short way"""
    o = {}
    for n in p.keys() | q.keys():
        a, b = p.get(n, 0), q.get(n, 0); d = b - a
        o[n] = a + (d if raw or n in ("rx", "ry") or n[-2:] in (".x", ".y") else (d + 180) % 360 - 180) * f
    return o


def pose_json(n, p):
    bones = [dict(b=b, a=round(p[b], 2), **{k: round(p[b + "." + k], 3) for k in "xy" if abs(p.get(b + "." + k, 0)) > 5e-4}) for b in B.BONE_ORDER]
    return dict(name=n, rx=round(p["rx"], 2), ry=round(p["ry"], 2), bones=bones)


def read_pose(p):
    q = {b["b"]: b["a"] for b in p["bones"]}; q.update({b["b"] + "." + k: b[k] for b in p["bones"] for k in "xy" if b.get(k)})
    q["rx"], q["ry"] = p.get("rx", 0), p.get("ry", 0); return q


# ------------------------------------------------------------------ rig
# parts that move like cloth (ClothData in ClothSim.cs explains the values)
CLOTHS = [dict(part=n, cols=3, rows=6, kTop=420, kHem=45, damping=5, drag=5, inertia=.4, breeze=.5, legs=.6, maxOffset=.6) for n in ("sobrefalda_lejos", "sobrefalda_cerca")] + [
    dict(part="falda", cols=3, rows=6, kTop=600, kHem=170, damping=8, drag=3, inertia=.4, breeze=.5, legs=.3, maxOffset=.22)]


def build_rig(sole_y):
    """sole_y: height of the ground in rig pixels (kept from the old rig, so the character stands where it always did)"""
    rest = to_pose(city_idle(0))
    foot_h = (Image.open(os.path.join(PARTS, "pie_cerca.png")).size[1] - 3 - IMG["pie_cerca"][1][1]) * IMG["pie_cerca"][0]
    hip_y = sole_y + (ANKLE_Y + foot_h) * K
    bones, absr = [], {}

    def bone(name, parent, off, length, at=None):
        """off: world offset from the parent joint (reference px, y up) with the parent at rest; at: distance along the parent bone"""
        if at is not None: lx, ly = at[0] * K, at[1] * K
        elif parent: lx, ly = B.rot(off[0] * K, off[1] * K, -88 if parent == "spine" else -absr[parent])
        else: lx, ly = off
        absr[name] = rest[name]
        bones.append(dict(name=name, parent=parent, x=round(lx, 3), y=round(ly, 3), angle=round((rest[name] - (absr[parent] if parent else 0)) % 360, 3), length=round(length * K, 2)))

    wrist = seg("antebrazo_cerca"); fist = math.radians(-14)
    bone("spine", "", (0, hip_y), 137)
    bone("neck", "spine", (-3, 137), 100)
    bone("armN", "spine", (-19, 117), seg("brazo_cerca"))
    bone("foreN", "armN", None, wrist, at=(seg("brazo_cerca"), 0))
    bone("handN", "foreN", None, 30, at=(wrist + 32 * math.cos(fist), 32 * math.sin(fist)))   # the grip of the sword
    bone("armF", "spine", (6, 117), seg("brazo_lejos"))
    bone("foreF", "armF", None, seg("antebrazo_lejos"), at=(seg("brazo_lejos"), 0))
    bone("handF", "foreF", None, 30, at=(seg("antebrazo_lejos"), 0))
    bone("hips", "spine", (0, 0), 38)
    for s, x in (("N", -4), ("F", 8)):
        o = "cerca" if s == "N" else "lejos"
        bone("thigh" + s, "hips", (x, -38), L1)
        bone("shin" + s, "thigh" + s, None, L2, at=(seg("muslo_" + o), 0))
        bone("foot" + s, "shin" + s, None, 40, at=(seg("bota_" + o), 0))

    parts = []

    def part(name, bone, angle=None, off=(0, 0), sprite=None, mode="", spring=None, pivot=None):
        """angle None: the piece's own pivot->tip line follows the bone; a number: fixed angle relative to the bone"""
        sprite = sprite or name; s, p, t = IMG[sprite]
        p = pivot or p
        native = math.degrees(math.atan2(-(t[1] - p[1]), t[0] - p[0])) if t else 0.0
        w, h = Image.open(os.path.join(PARTS, sprite + ".png")).size
        d = dict(name=name, sprite=sprite, bone=bone, order=len(parts) * 10, x=round(off[0] * K, 3), y=round(off[1] * K, 3),
                 angle=round((0 if angle is None else angle) - native, 3), sx=round(s * K, 5), sy=round(s * K, 5),
                 px=round(p[0] / w, 5), py=round(1 - p[1] / h, 5), w=w, h=h,
                 tint=FAR if name.endswith("lejos") and "sobrefalda" not in name else [1, 1, 1], mode=mode)
        if spring: d.update(springK=spring[0], springC=spring[1], springMax=spring[2])
        parts.append(d)

    def on(bone, off, deg): return B.rot(off[0], off[1], -deg)      # upright offset -> local offset on a bone that rests at deg
    H = 269.42
    # back to front
    part("mano_abierta_lejos", "handF", mode="city"); part("mano_puno_lejos", "handF", mode="combat")
    part("brazo_lejos", "armF"); part("antebrazo_lejos", "foreF")
    sheath = dict(off=on("hips", (30, -6), H), spring=(260, 14, 14))
    part("vaina_con_espada", "hips", -132 - H, mode="city", **sheath); part("vaina_vacia", "hips", -132 - H, mode="combat", **sheath)
    part("sobrefalda_lejos", "hips", -H, off=on("hips", (4, 0), H), spring=(170, 9, 22))
    for s, o in (("F", "lejos"), ("N", "cerca")):
        part("pie_" + o, "foot" + s, -FLAT[s]); part("bota_" + o, "shin" + s); part("muslo_" + o, "thigh" + s)      # the leg always over the boot
        part("rodillera_" + o, "shin" + s, -270, off=on("shin", (6, 4), 270))
    part("falda", "hips", -H, off=on("hips", (1, -2), H), spring=(260, 13, 10))
    part("sobrefalda_cerca", "hips", -H, off=on("hips", (-1, 0), H), spring=(170, 9, 22))
    part("cabeza", "neck", -90); part("torso", "spine"); part("cinturon", "spine", -88, off=on("spine", (-1, 3), 88))
    s, p, _ = IMG["cabello_atras"]
    part("cabello_atras", "neck", -90, off=on("neck", ((HAIR_PIVOT[0] - p[0]) * s, (p[1] - HAIR_PIVOT[1]) * s), 90), spring=(150, 9, 9), pivot=HAIR_PIVOT)
    part("cabello_frente", "neck", -90); part("tiara", "neck", -90)
    part("sword", "handN", sprite="espada", mode="combat")
    part("mano_abierta_cerca", "foreN", -2, off=(wrist, 0), mode="city", spring=(420, 24, 14)); part("mano_agarre_cerca", "foreN", -14, off=(wrist, 0), mode="combat")
    part("brazo_cerca", "armN"); part("antebrazo_cerca", "foreN")
    part("hombrera", "spine")
    views, orders, joints = build_views(bones, parts, absr)
    return dict(unit=B.UNIT, rigScale=B.RIG_SCALE, swordPart="sword", swordTipX=.5, swordTipY=round(1 - 478 / 484, 5), baseView="side", faceNames=FACES, viewNames=["front", "front34", "back34", "back"] + [v for v in VIEWS if v not in ("front34", "back34")],
                bones=bones, parts=parts, views=views, viewOrders=orders, viewBones=joints, cloths=CLOTHS)


def build_views(bones, parts, absr):
    base = {p["name"]: p for p in parts}; views, orders, joints = [], [], []
    for view, table in VIEWS.items():
        for name, (s, p, t, off) in table.items():
            b = base[name]; sx, sy = s if isinstance(s, tuple) else (s, s)
            _, bp, bt = IMG[b["sprite"]]
            native = lambda q, r: math.degrees(math.atan2(-(r[1] - q[1]), r[0] - q[0])) if r else 0.0
            w, h = Image.open(os.path.join(PARTS, "%s__%s.png" % (b["sprite"], view))).size
            x, y = (b["x"], b["y"]) if off is None else B.rot(off[0] * K, off[1] * K, -UPRIGHT[b["bone"]])
            views.append(dict(part=name, view=view, x=round(x, 3), y=round(y, 3), angle=round(b["angle"] + native(bp, bt) - native(p, t), 3),
                              sx=round(sx * K, 5), sy=round(sy * K, 5), px=round(p[0] / w, 5), py=round(1 - p[1] / h, 5), w=w, h=h))
        for name, (after, k) in VIEW_ORDER[view].items(): orders.append(dict(part=name, view=view, order=base[after]["order"] + k))
        for name, off in VIEW_JOINTS[view].items():
            parent = next(b["parent"] for b in bones if b["name"] == name)
            x, y = B.rot(off[0] * K, off[1] * K, -88 if parent == "spine" else -absr[parent])
            joints.append(dict(bone=name, view=view, x=round(x, 3), y=round(y, 3)))
    return views, orders, joints


UPRIGHT = {"spine": 88, "neck": 90, "hips": 269.42, "shinN": 270, "shinF": 270}     # bone angle at which the offsets above are upright


def in_view(r, view, face=""):
    """the rig with every part switched to one view, and the head to one face (for previews)"""
    v = {q["part"]: q for q in r["views"] if q["view"] == view}; o = {q["part"]: q["order"] for q in r["viewOrders"] if q["view"] == view}
    j = {q["bone"]: q for q in r["viewBones"] if q["view"] == view}
    parts = [dict(p, **{k: c for k, c in v[p["name"]].items() if k not in ("part", "view")}, sprite=p["sprite"] + "__" + view) if p["name"] in v else dict(p) for p in r["parts"]]
    for p in parts:
        p["order"] = o.get(p["name"], p["order"])
        if face and p["name"] == "cabeza": p["sprite"] += "__" + face
    return [dict(b, x=j[b["name"]]["x"], y=j[b["name"]]["y"]) if b["name"] in j else b for b in r["bones"]], parts


# ------------------------------------------------------------------ poses
LIFT = {"uppercut_strike": 12, "castUp_strike": 6, "death_b": 22}      # poses that are off the ground on purpose
HIPS = {"death_a": 278, "death_b": 305, "death_end": 354}                # the skirt follows the body when she falls
REBUILT = ("idle_", "walk_", "city_", "combat_", "magia_")


def sole(rig, pose, everything=False):
    w = rig.fk(pose)
    return min(c[1] for p in rig.parts if everything or p["bone"] in ("footN", "footF") for c in rig.corners(p, w))


FACES = ["grito", "esfuerzo", "dolor", "desmayo"]      # cabeza__<face>.png and cabeza__front34__<face>.png
# expressions of the clips (seconds) and, unless a move brings its own "faces", of every attack
CLIP_FACES = {"Hurt": [(0, "dolor")], "Stunned": [(0, "dolor")], "Death": [(0, "dolor"), (.5, "desmayo")]}
MOVE_FACES = [("Startup", 0, "esfuerzo"), ("Active", 0, "grito"), ("Recovery", .35, "esfuerzo"), ("Recovery", .8, "")]


def build_anim(rig, old):
    ground = sole(rig, dict(to_pose(city_idle(0)), ry=0, rx=0)) - 1 * K
    poses = {}
    for p in old["poses"]:
        if p["name"].startswith(REBUILT): continue
        q = read_pose(p); q["ry"] = 0
        q["hips"] = HIPS.get(p["name"], q["hips"])
        q["ry"] = ground - sole(rig, q, p["name"] == "death_end") + LIFT.get(p["name"], 0)
        poses[p["name"]] = q
    # the two extremes of the breathing; other clips and moves start from or end in them
    poses["idle_a"], poses["idle_b"] = to_pose(city_idle(0)), to_pose(city_idle(.5))
    poses["combat_idle_a"], poses["combat_idle_b"] = to_pose(combat_idle(0)), to_pose(combat_idle(.5))
    N = 16
    for i in range(N):
        f = i / N
        for n, motion in dict(city_walk=city_walk, combat_walk=combat_walk, combat_run=combat_run, city_idle=city_idle, combat_idle=combat_idle).items(): poses["%s_%02d" % (n, i)] = to_pose(motion(f))

    for g, (a, b) in MAGIC.items(): poses["magia_%s_a" % g], poses["magia_%s_b" % g] = magic_pose(a), magic_pose(b)
    basic = next((m for m in old["moves"] if m["move"] == "SlashDown"), {}).get("keys") or []
    for m in old["moves"]:
        if m["move"] in MAGIC_MOVES: m["keys"] = magic_keys(MAGIC_MOVES[m["move"]]); m["castBone"] = "handF"
        elif m["move"] in SWORD_MAGIC and basic: m["keys"] = [dict(k) for k in basic]; m.pop("castBone", None)

    def cycle(name, prefix, length, stride=0.0):
        return dict(name=name, length=length, loop=True, linear=True, stride=round(stride, 4),
                    keys=[dict(t=round(length * i / N, 4), pose="%s_%02d" % (prefix, i % N)) for i in range(N + 1)])

    keep = [c for c in old["clips"] if c["name"] in ("Hurt", "Stunned", "Death")]
    for c in keep:
        for k in c["keys"]:
            if k["pose"] in ("idle_a", "idle_b"): k["pose"] = "combat_" + k["pose"]
    clips = [cycle("Idle", "city_idle", 4.4), cycle("Walk", "city_walk", .96, 2 * CITY_A / CITY_T * K * B.UNIT * B.RIG_SCALE),
             cycle("CombatIdle", "combat_idle", 1.5), cycle("CombatWalk", "combat_walk", .8),
             cycle("CombatRun", "combat_run", .48, 2 * RUN_A / RUN_T * K * B.UNIT * B.RIG_SCALE)] + keep
    side = GUARD_KEY["sideParts"]; neck = [p["name"] for p in rig.parts if p["bone"] == "neck"]
    for c in clips:
        if c["name"] == "CombatRun": c["swaps"] = [dict(t=0, view="palma", only=["mano_agarre_cerca", "brazo_cerca", "antebrazo_cerca"])]
        elif c["name"].startswith("Combat"):
            c["swaps"] = [dict(t=0, view=GUARD_KEY["view"], only=[p["name"] for p in rig.parts if p["name"] not in side + neck]), dict(t=0, view=GUARD_KEY["headView"], only=neck + side)]
    for c in clips:
        if c["name"] in CLIP_FACES: c["faces"] = [dict(t=t, face=f) for t, f in CLIP_FACES[c["name"]]]
    for m in old["moves"]:
        for s in m.get("swaps") or []:
            s["view"] = {"back": "back34", "front": "side"}.get(s["view"], s["view"])
    return poses, dict(stances=old["stances"],
                       guard=GUARD_KEY, poses=[pose_json(n, p) for n, p in poses.items()],
                       clips=clips, moves=old["moves"], moveFaces=[dict(phase=p, t=t, face=f) for p, t, f in MOVE_FACES])


def main():
    path = lambda n: os.path.join(B.OUT_DIR, n)
    old_rig = json.load(open(path("anya_rig.json"), encoding="utf-8")); old = json.load(open(path("anya_anim.json"), encoding="utf-8"))
    r = build_rig(old_rig.get("groundY", GROUND_Y)); r["groundY"] = GROUND_Y
    rig = B.Rig(r["bones"], r["parts"])
    poses, anim = build_anim(rig, old)
    json.dump(r, open(path("anya_rig.json"), "w", encoding="utf-8"), indent=1)
    json.dump(anim, open(path("anya_anim.json"), "w", encoding="utf-8"), indent=1)
    print("wrote rig (%d bones, %d parts) and anim (%d poses, %d clips, %d moves)" % (len(r["bones"]), len(r["parts"]), len(poses), len(anim["clips"]), len(anim["moves"])))
    if "--preview" in sys.argv:
        out = sys.argv[sys.argv.index("--preview") + 1]; B.PREVIEW = out
        city = B.Rig(r["bones"], [p for p in r["parts"] if p["mode"] != "combat"]); fight = B.Rig(r["bones"], [p for p in r["parts"] if p["mode"] != "city"])
        for view in ("front34", "back34"):
            vb, vp = in_view(r, view)
            B.sheet(B.Rig(vb, [p for p in vp if p["mode"] != "combat"]), poses, ["idle_a"] + ["city_walk_%02d" % i for i in range(0, 16, 4)], view + "_city.png", cols=5)
            B.sheet(B.Rig(vb, [p for p in vp if p["mode"] != "city"]), poses, ["combat_idle_a", "slashDown_windup", "slashDown_strike", "stance_Low", "pierce_strike"], view + "_combat.png", cols=5)
        B.sheet(city, poses, ["idle_a", "idle_b"] + ["city_walk_%02d" % i for i in range(0, 16, 4)], "city.png")
        B.sheet(fight, poses, ["combat_idle_a", "combat_idle_b"] + ["combat_walk_%02d" % i for i in range(0, 16, 4)], "combat.png")
        B.sheet(fight, poses, [n for n in poses if n.split("_")[-1] in ("Mid", "High", "Low", "Forward", "windup", "strike", "peak", "a", "b", "end") and not n.startswith(("idle", "combat"))] + ["stunned"], "moves.png", cols=8, cell=(300, 370))


GROUND_Y = -0.86      # height of the soles in rig pixels, measured on the old placeholder rig

if __name__ == "__main__":
    main()
