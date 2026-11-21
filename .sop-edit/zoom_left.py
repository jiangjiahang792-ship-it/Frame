# -*- coding: utf-8 -*-
"""放大图片左侧基准区域并叠加坐标网格，便于确认红线对应的像素位置。"""
from PIL import Image, ImageDraw

SRC = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\inner_conductor.png"
OUT = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\left_zoom.png"
img = Image.open(SRC).convert("RGB")
box = (40, 150, 260, 340)
crop = img.crop(box).resize(((box[2]-box[0])*4, (box[3]-box[1])*4), Image.LANCZOS)
d = ImageDraw.Draw(crop)
for x in range(0, crop.width, 40):
    d.line([(x, 0), (x, crop.height)], fill=(255, 0, 0), width=1)
    d.text((x+2, 2), str(40 + x//4), fill=(255, 0, 0))
for y in range(0, crop.height, 40):
    d.line([(0, y), (crop.width, y)], fill=(0, 0, 255), width=1)
    d.text((2, y+2), str(150 + y//4), fill=(0, 0, 255))
crop.save(OUT)
print(OUT, crop.size)
