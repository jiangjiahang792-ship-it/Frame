# -*- coding: utf-8 -*-
"""把图4的左侧尺寸基准从凸台右边缘移到左边缘，并重绘箭头。"""
from PIL import Image, ImageDraw

SRC = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\inner_conductor.png"
OUT = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\inner_conductor_edited.png"

base = Image.open(SRC).convert("RGB")
scale = 4
w, h = base.size
overlay = Image.new("RGBA", (w * scale, h * scale), (255, 255, 255, 0))
d = ImageDraw.Draw(overlay)

# 清除旧的左侧延伸线和旧箭头；区域只覆盖尺寸线，不碰凸台及产品轮廓。
d.rectangle([88 * scale, 80 * scale, 152 * scale, 285 * scale], fill=(255, 255, 255, 255))

# 新基准：凸台左边缘 x=92，向上引线至尺寸线高度。
d.line([(92 * scale, 88 * scale), (92 * scale, 286 * scale)], fill=(0, 0, 0, 255), width=2 * scale)

# 新箭头尖 x=101，箭头两翼与原图角度一致；水平线接回原线。
tip = (101 * scale, 134 * scale)
d.line([tip, (118 * scale, 125 * scale)], fill=(0, 0, 0, 255), width=2 * scale)
d.line([tip, (118 * scale, 143 * scale)], fill=(0, 0, 0, 255), width=2 * scale)
d.line([(101 * scale, 134 * scale), (155 * scale, 134 * scale)], fill=(0, 0, 0, 255), width=3 * scale)

overlay = overlay.resize((w, h), Image.LANCZOS)
result = Image.alpha_composite(base.convert("RGBA"), overlay).convert("RGB")
result.save(OUT)
print(OUT)

# 生成对照放大图
box = (60, 70, 180, 320)
crop = result.crop(box).resize(((box[2] - box[0]) * 4, (box[3] - box[1]) * 4), Image.LANCZOS)
crop.save(r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\inner_conductor_edited_zoom.png")
