# -*- coding: utf-8 -*-
"""测试把图1的 VML 箭头改为显式 from/to 后的渲染效果。"""
from docx import Document

SRC = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"
OUT = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\test_arrow.docx"
VML = "{urn:schemas-microsoft-com:vml}"

doc = Document(SRC)
group = doc.paragraphs[19]._p.find(".//" + VML + "group")
line = group.find(VML + "line")
if line is None:
    raise SystemExit("未找到箭头")
line.attrib.pop("style", None)
line.set("from", "510,335")
line.set("to", "300,410")
doc.save(OUT)
print(OUT)
