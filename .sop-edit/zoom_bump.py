# -*- coding: utf-8 -*-
"""超放大凸台区域，确认基准边的准确像素。"""
from PIL import Image

SRC = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\inner_conductor.png"
OUT = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\bump_zoom.png"
img = Image.open(SRC).convert("RGB")
box = (80, 270, 135, 340)
crop = img.crop(box).resize(((box[2]-box[0])*14, (box[3]-box[1])*14), Image.NEAREST)
crop.save(OUT)
print(OUT, crop.size)
