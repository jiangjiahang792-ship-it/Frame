# -*- coding: utf-8 -*-
"""测试为 VML group 补充 coordsize/coordorigin 后的版式。"""
import re
import sys
from docx import Document

SRC = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"
OUT = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\test_coordsize.docx"
VML = "{urn:schemas-microsoft-com:vml}"

doc = Document(SRC)
count = 0
for group in doc.element.body.iter(VML + "group"):
    style = group.get("style") or ""
    match = re.search(r"height:([0-9.]+)pt", style)
    if not match:
        continue
    height_pt = float(match.group(1))
    height_units = round(height_pt / 0.48)
    group.set("coordsize", f"1000,{height_units}")
    group.set("coordorigin", "0,0")
    count += 1
doc.save(OUT)
print(OUT, count)
