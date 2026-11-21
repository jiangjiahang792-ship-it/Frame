# -*- coding: utf-8 -*-
"""分析内导体图片左侧尺寸线的像素位置。"""
from PIL import Image
import numpy as np

SRC = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\inner_conductor.png"
im = Image.open(SRC).convert("L")
a = np.array(im)
print("size", im.size)

def runs(values, min_len=1):
    out = []
    start = None
    for i, v in enumerate(values):
        if v and start is None:
            start = i
        elif not v and start is not None:
            if i - start >= min_len:
                out.append((start, i - 1))
            start = None
    if start is not None:
        out.append((start, len(values) - 1))
    return out

for y in [90, 100, 110, 120, 125, 130, 135, 140, 150, 200, 240, 260, 280, 290, 300]:
    print(f"row {y}:", runs(a[y] < 100, 1))

for x in [90, 95, 98, 99, 100, 101, 105, 110, 115, 118, 119, 120, 121, 125, 130]:
    print(f"col {x}:", runs(a[:, x] < 100, 1))
