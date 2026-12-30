#!/usr/bin/env python3
"""Draws the foreshortened swords: espada__z_cerca.png (tip towards the camera) and espada__z_lejos.png (tip going away).
Same canvas and hand position as espada.png; the seen length is set per keyframe with "blade"."""
import os
import cv2
import numpy as np
P = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Anya/Parts/")
s = cv2.imread(P + "espada.png", -1).astype(np.float32); s[..., :3] *= s[..., 3:] / 255
h, w = s.shape[:2]; A, B = 128.0, 479.0                       # end of the guard, tip
y, x = np.mgrid[:h, :w].astype(np.float32)
u = np.clip((y - A) / (B - A), 0, 1)
for name, d in (("cerca", 1 / 1.8), ("lejos", 1.9)):          # d = distance of the tip to the camera, with the hand at 1
    v = u * d / (1 + (d - 1) * u) if d < 1 else u * 1.0
    o = cv2.remap(s, (x - 56) * (1 + (d - 1) * v) + 56, np.where((y > A) & (y < B), v * (B - A) + A, y), cv2.INTER_CUBIC, borderValue=0)
    o = np.clip(o, 0, 255); o[..., :3] = np.clip(o[..., :3] * 255 / np.maximum(o[..., 3:], 1), 0, 255)
    cv2.imwrite(P + "espada__z_%s.png" % name, o.astype(np.uint8))
