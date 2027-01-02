#!/usr/bin/env python3
"""Cuts the sword sheets (blade, hilt and scabbard drawn apart on parchment) and assembles them for the game.
   python tools/anya/build_swords.py <folder with the sheets: recruit.jpg, guard.jpg...> [id ...]      (needs opencv-python-headless and scipy)
Writes Assets/Resources/Anya/Swords/<id>/: espada, espada__z_cerca, espada__z_lejos, vaina_con_espada, vaina_vacia, and where each one is held in
Assets/Resources/Anya/anya_swords.json. The recruit sword is the base art, so it goes to Parts/ with the canvas that IMG has in build_painted.py.
To add a sword: save its sheet as <id>.jpg, add a line to SWORDS and run the script with its id. Measurements are pixels of the sheet, y down."""
import json
import os
import sys
import uuid
import cv2
import numpy as np
from scipy import ndimage as nd

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Anya/")
REF = .62            # the rig draws every sword image at this scale (IMG["espada"] in build_painted.py)
PAD = 3
WORLD = .47 * .006   # world units of a reference px
# weapon: name in Gear.Weapons. length: whole sword, in reference px (Anya is about 600 tall; the old sword was 298).
# blade: y where the blade ends and the tang begins. seat: y of the hilt where that line lands. grip: y of the hand.
# mouth: y of the hilt that rests on the mouth of the scabbard. holes: openings through which the parchment shows.
# Optional: turn (degrees that the blade / the scabbard are turned to stand upright), flip (mirrored hilt), over (hilt in front of the blade),
# neck=False (no blade between hilt and scabbard), hide (rows of the hilt above this one are inside the scabbard), erase (boxes x0, y0, x1, y1 of the scabbard to drop, for straps that are cut short or stick out).
SWORDS = {
    "recruit": dict(weapon="Recruit Sword", length=300, blade=847, seat=682, grip=872, mouth=690, holes=[(739, 462), (737, 362), (734, 557)]),
    "guard": dict(weapon="Guard Sword", length=324, blade=886, seat=480, grip=738, mouth=478, over=True, hide=446, neck=False, holes=[(774, 311), (595, 311)], erase=[(798, 280, 864, 306)]),
    "sergeant": dict(weapon="Sergeant's Blade", length=340, blade=921, seat=572, grip=812, mouth=580, holes=[(787, 487), (772, 395), (771, 578)],
                     erase=[(767, 0, 864, 1152), (750, 340, 767, 377), (750, 415, 767, 560), (750, 598, 767, 660)]),
    "lieutenant": dict(weapon="Lieutenant's Saber", length=340, blade=872, seat=420, grip=626, mouth=424, turn=(5, 4.2), flip=True,
                       holes=[(485, 616), (762, 445), (739, 551), (762, 683), (723, 315), (380, 486), (477, 492), (488, 515), (506, 491), (489, 485), (457, 475), (466, 495)]),
    "captain": dict(weapon="Captain's Claymore", length=358, blade=855, seat=620, grip=850, mouth=632, holes=[(616, 378), (549, 428), (625, 778), (563, 829)], erase=[(0, 0, 632, 1152)]),
    "marshal": dict(weapon="Marshal's Blade", length=408, blade=898, seat=499, grip=768, mouth=508, holes=[(631, 294), (634, 481)], erase=[(0, 0, 637, 1152), (637, 255, 650, 276), (637, 315, 651, 332), (637, 443, 652, 461), (637, 499, 653, 517)]),
    "royal_guard": dict(weapon="Royal Guard Greatsword", length=430, blade=947, seat=392, grip=640, mouth=400, holes=[(785, 333), (775, 511), (616, 737), (622, 800)]),
}


def cut(path, holes):
    """the three pieces, left to right: premultiplied BGRA images as big as the sheet, and their boxes"""
    im = cv2.imread(path).astype(np.float32); lab = cv2.cvtColor(im / 255, cv2.COLOR_BGR2LAB)
    never = nd.binary_dilation((lab[..., 0] < 80) | (lab[..., 1] > 5) | (lab[..., 2] < 8), iterations=3); m = never
    for _ in range(4):                                            # the parchment without the drawings
        k = (~m).astype(np.float32)
        paper = cv2.GaussianBlur(lab * k[..., None], (0, 0), 40) / np.maximum(cv2.GaussianBlur(k, (0, 0), 40)[..., None], 1e-3)
        d = np.sqrt(((lab - paper) ** 2).sum(2)); m = never | nd.binary_dilation(d > 9, iterations=4)
    L, _ = nd.label(d <= 11); big = np.bincount(L[L > 0]).argmax(); back = L == big
    for x, y in holes:
        near = L[y - 12:y + 13, x - 12:x + 13]; near = near[(near > 0) & (near != big)]
        if near.size: back |= L == np.bincount(near).argmax()
        else: print("  no opening at", x, y)
    solid, _ = nd.label(L != big); boxes = nd.find_objects(solid); area = np.bincount(solid.ravel())[1:]
    ids = [i for i in np.argsort(-area) if boxes[i][0].stop - boxes[i][0].start > 300 and boxes[i][1].start > 60 and area[i] > 25000][:3]
    ids.sort(key=lambda i: boxes[i][1].start + boxes[i][1].stop)
    a = np.clip((d - 4) / np.maximum(nd.maximum_filter(d, 7) * .75 - 4, 8), 0, 1)
    a[nd.distance_transform_edt(~back) > 3] = 1; a[nd.distance_transform_edt(back) > 1.5] = 0
    bg = cv2.cvtColor(paper.astype(np.float32), cv2.COLOR_LAB2BGR) * 255
    col = np.clip((im - (1 - a[..., None]) * bg) / np.maximum(a[..., None], .15), 0, 255)
    out = []
    for i in ids:
        al = a * nd.binary_dilation(solid == i + 1, iterations=2); ys, xs = np.where(al > .5)
        out.append((np.dstack([col * al[..., None], al * 255]).astype(np.float32), (xs.min(), ys.min(), xs.max(), ys.max())))
    return out


def place(img, src, dst, s, size, deg=0., flip=False):
    """the piece with its point src on dst, at scale s, turned deg (clockwise on screen)"""
    c, n = np.cos(np.radians(deg)) * s, np.sin(np.radians(deg)) * s
    M = np.array([[c, -n], [n, c]]) @ np.diag([-1. if flip else 1., 1.])
    A = np.hstack([M, (np.array(dst, float) - M @ np.array(src, float))[:, None]])
    k = 4                                                         # supersampled, so that the small details do not flicker
    big = cv2.warpAffine(img, np.vstack([A * k + [[0, 0, (k - 1) / 2]] * 2])[:2], (size[0] * k, size[1] * k), flags=cv2.INTER_LINEAR)
    return cv2.resize(big, size, interpolation=cv2.INTER_AREA)


def over(top, under): return top + under * (1 - top[..., 3:] / 255)


def centre(img, y0, y1):
    """middle of the piece between two rows"""
    xs = np.where(img[y0:y1, :, 3].max(0) > 128)[0]; return (xs.min() + xs.max()) / 2


def save(path, img):
    o = img.copy(); o[..., :3] = np.clip(o[..., :3] * 255 / np.maximum(o[..., 3:], 1), 0, 255); cv2.imwrite(path, np.clip(o, 0, 255).astype(np.uint8))


def meta(path):
    """import settings of the other pieces, with an id of its own that does not change from run to run"""
    if os.path.exists(path + ".meta"): return
    name = os.path.relpath(path, ROOT).replace(os.sep, "/"); guid = uuid.uuid5(uuid.NAMESPACE_URL, "anya/" + name).hex
    if os.path.isdir(path): t = "fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid
    elif path.endswith(".json"): t = "fileFormatVersion: 2\nguid: %s\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid
    else:
        L = open(ROOT + "Parts/torso.png.meta", encoding="utf-8").read().split("\n"); L[1] = "guid: " + guid; t = "\n".join(L)
    open(path + ".meta", "w", encoding="utf-8", newline="\n").write(t)


def turned(s, a, b, x):
    """foreshortened swords: the tip towards the camera (cerca) or away from it (lejos). a: end of the guard, b: tip, x: middle of the grip"""
    h, w = s.shape[:2]; yy, xx = np.mgrid[:h, :w].astype(np.float32); u = np.clip((yy - a) / (b - a), 0, 1)
    for name, d in (("cerca", 1 / 1.8), ("lejos", 1.9)):          # d = distance of the tip to the camera, with the hand at 1
        v = u * d / (1 + (d - 1) * u) if d < 1 else u
        o = cv2.remap(s, ((xx - x) * (1 + (d - 1) * v) + x).astype(np.float32), np.where((yy > a) & (yy < b), v * (b - a) + a, yy).astype(np.float32), cv2.INTER_LINEAR)
        yield name, o


def trim(imgs, pivot, fixed=None):
    """crops images that share a canvas; returns them and the new pivot"""
    if fixed: x0, y0, w, h = int(pivot[0]) - fixed[0], int(pivot[1]) - fixed[1], fixed[2], fixed[3]
    else:
        ys, xs = np.where(np.max([i[..., 3] for i in imgs], 0) > 8); x0, y0 = xs.min() - PAD, ys.min() - PAD; w, h = xs.max() + PAD + 1 - x0, ys.max() + PAD + 1 - y0
    for i in imgs:
        rest = i[..., 3].copy(); rest[y0:y0 + h, x0:x0 + w] = 0
        if rest.max() > 60: print("  WARNING: something is left out of the canvas")
    return [i[y0:y0 + h, x0:x0 + w] for i in imgs], (pivot[0] - x0, pivot[1] - y0)


def box(pivot, img): h, w = img.shape[:2]; return dict(w=w, h=h, px=round(pivot[0] / w, 5), py=round(1 - pivot[1] / h, 5))


def build(sheets, name):
    q = SWORDS[name]; (blade, bb), (hilt, hb), (sheath, sb) = cut(os.path.join(sheets, name + ".jpg"), q["holes"]); print(name, bb, hb, sb)
    for x0, y0, x1, y1 in q.get("erase", ()): sheath[y0:y1, x0:x1] = 0
    ys, xs = np.where(sheath[..., 3] > 128); sb = (xs.min(), ys.min(), xs.max(), ys.max())
    tip = np.array([np.where(blade[bb[1] + 2, :, 3] > 60)[0].mean(), bb[1]])
    blade *= nd.binary_dilation(nd.binary_opening(blade[..., 3] > 128, np.ones((5, 5))), iterations=3)[..., None]      # specks of the glow
    blade[q["blade"]:] = 0; flip = q.get("flip", False); tb, ts = q.get("turn", (0, 0))
    bx = centre(blade, q["blade"] - 6, q["blade"]); hx = centre(hilt, q["grip"] - 3, q["grip"] + 4) if not flip else centre(hilt[:, :440], q["grip"] - 3, q["grip"] + 4)
    s = q["length"] / REF / ((q["blade"] - bb[1]) + (hb[3] - q["seat"])); N = (700, 900); P = (350, 260)          # P: the hand
    # in the hand: the tip points down. The edge of the saber faces what she cuts, so the whole sword is mirrored there
    seat = (P[0], P[1] + (q["grip"] - q["seat"]) * s)
    H = place(hilt, (hx, q["grip"]), P, s, N, 180, flip); B = place(blade, (bx, q["blade"]), seat, s, N, 180 + tb)
    held = over(H, B) if q.get("over") else over(B, H); t = np.radians(180 + tb); v = (tip - (bx, q["blade"])) * s
    end = np.array([seat[0] + np.cos(t) * v[0] - np.sin(t) * v[1], seat[1] + np.sin(t) * v[0] + np.cos(t) * v[1]])
    if flip: held = held[:, ::-1]; end[0] = N[0] - 1 - end[0]; P = (N[0] - 1 - P[0], P[1]); seat = (P[0], seat[1])
    base = name == "recruit"
    a = seat[1]; views = [held] + [i for _, i in turned(held, a, end[1], P[0])]
    views, p = trim(views, P, (72, 88, 144, 502) if base else None); end = end - np.array(P) + p
    # sheathed: the scabbard with its mouth up and the hilt on it, pommel up
    mx = centre(sheath, sb[1] + 2, sb[1] + 20) if not ts else centre(sheath, sb[1] + 2, sb[1] + 12); M = (350, 330)
    S = place(sheath, (mx, sb[1]), M, s, N, ts)
    hilt2 = hilt.copy(); hilt2[:q.get("hide", 0)] = 0; neck = place(blade, (bx, q["blade"]), (M[0], M[1] - (q["seat"] - q["mouth"]) * s), s, N, 180 + tb)
    yy = np.arange(N[1])[:, None]; wide = S[int(M[1] + 40 * s):int(M[1] + 60 * s), :, 3].max(0) > 128; neck = neck * ((yy < M[1] + 30 * s) & wide[None])[..., None]
    neck *= q.get("neck", True)
    full = over(place(hilt2, (hx, q["mouth"]), M, s, N, 180 + ts, flip), over(S, neck))
    (full, S), m = trim([full, S], M, (72, 160, 144, 508) if base else None)
    out = ROOT + ("Parts/" if base else "Swords/%s/" % name); os.makedirs(out, exist_ok=True)
    for f, i in zip(("espada", "espada__z_cerca", "espada__z_lejos", "vaina_con_espada", "vaina_vacia"), views + [full, S]): save(out + f + ".png", i); meta(out + f + ".png")
    print("  tip", end.round(1), "hand", p, "canvas", views[0].shape[1::-1], "scabbard", full.shape[1::-1], m)
    h, w = views[0].shape[:2]; print("  from hand to tip: %.3f world units (see reach in Gear.Weapons)" % (np.hypot(*(end - np.array(p))) * REF * WORLD))
    e = dict(weapon=q["weapon"], folder=name, tipX=round(end[0] / w, 5), tipY=round(1 - end[1] / h, 5))
    if tb:                                                        # curved blade: its middle line, from the tip to the guard
        rows = np.linspace(end[1] - 12, a + (p[1] - P[1]) + 18, 9); e["curve"] = [e["tipX"], e["tipY"]]
        for y in rows: xs = np.where(views[0][int(y), :, 3] > 128)[0]; e["curve"] += [round((xs.min() + xs.max()) / 2 / w, 5), round(1 - y / h, 5)]
    return None if base else dict(e, held=box(p, views[0]), sheath=box(m, full))


if __name__ == "__main__":
    f = ROOT + "anya_swords.json"; table = {e["folder"]: e for e in json.load(open(f))["swords"]} if os.path.exists(f) else {}
    for n in sys.argv[2:] or SWORDS:
        e = build(sys.argv[1], n)
        if e: table[n] = e; meta(ROOT + "Swords/" + n)
    json.dump(dict(swords=[table[n] for n in SWORDS if n in table]), open(f, "w"), indent=1); meta(f); meta(ROOT + "Swords")
