#!/usr/bin/env python3
"""The legs are drawn over the boots, so the lower end of every thigh image gets a rounded, outlined edge, and the side kneepads
lose the bit of strap that used to hide in the boot. Run once on freshly cut images: images already done are skipped."""
import os
import cv2
import numpy as np
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Anya/Parts/")
INK = (30, 32, 62)      # BGR of the outline


def round_end(name, bottom, h=13):
    i = cv2.imread(P + name, -1); K = 8
    xs = np.where(i[bottom - h, :, 3] > 128)[0]; x0, x1 = xs.min(), xs.max(); cx, rx = (x0 + x1 + 1) / 2, (x1 - x0 + 1) / 2
    y, x = np.mgrid[:i.shape[0] * K, :i.shape[1] * K].astype(np.float32); x, y = (x + .5) / K, (y + .5) / K
    r = np.sqrt(((x - cx) / rx) ** 2 + (np.maximum(y - (bottom - h), 0) / h) ** 2)
    small = lambda m: cv2.resize(m.astype(np.float32), (i.shape[1], i.shape[0]), interpolation=cv2.INTER_AREA)
    keep = small((y < bottom - h) | (r <= 1)); line = small((y >= bottom - h) & (r <= 1) & (r > 1 - 1.6 / h)) * (i[..., 3] / 255.0)
    if i[bottom:, :, 3].max(initial=0) == 0: return False           # already done
    i[..., :3] = i[..., :3] * (1 - line[..., None]) + np.array(INK) * line[..., None]
    i[..., 3] = i[..., 3] * keep; cv2.imwrite(P + name, i); return True


for s in ("cerca", "lejos"):
    for v, bottom in (("", 187), ("__front34", 174), ("__back34", 172)):
        n = "muslo_%s%s.png" % (s, v); print(n, cv2.imread(P + n, -1).shape[0], round_end(n, bottom))
    n = "rodillera_%s.png" % s; i = cv2.imread(P + n, -1)
    if i[33, 7, 3] > 0:
        i[22:43, :13, 3] = 0; ink = i[24:41, 13:15, 3] > 0; i[24:41, 13:15][ink, :3] = INK; cv2.imwrite(P + n, i)
