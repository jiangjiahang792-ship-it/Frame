# -*- coding: utf-8 -*-
"""定位“内导体压接后的尺寸位置”图，并导出原始图片。"""
import sys
from pathlib import Path
from docx import Document
from docx.oxml.ns import qn
from PIL import Image

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\locate_image.txt",
    "w", encoding="utf-8", newline="\n")

PATH = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"
OUT = Path(r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted")
OUT.mkdir(exist_ok=True)

doc = Document(PATH)
body = doc.element.body
children = list(body)
for i, child in enumerate(children):
    if not child.tag.endswith('}p'):
        continue
    text = ''.join(child.itertext())
    if '内导体压接后的尺寸位置' not in text:
        continue
    print("caption index", i, "text", text)
    # 向前找最近的含图片段落
    for j in range(i - 1, max(-1, i - 5), -1):
        blips = children[j].findall('.//' + qn('a:blip'))
        if blips:
            print("figure paragraph index", j)
            for blip in blips:
                rid = blip.get(qn('r:embed'))
                print("rId", rid)
                part = doc.part.related_parts[rid]
                print("partname", part.partname, "content_type", part.content_type, "bytes", len(part.blob))
                suffix = Path(str(part.partname)).suffix or '.png'
                target = OUT / f"inner_conductor{suffix}"
                target.write_bytes(part.blob)
                with Image.open(target) as im:
                    print("image size", im.size, "mode", im.mode, "format", im.format)
                print("saved", target)
            break
