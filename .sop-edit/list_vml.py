# -*- coding: utf-8 -*-
"""列出文档中的 VML 图形组及其尺寸，定位 Word 中可能缩放异常的图。"""
import sys
from docx import Document
from docx.oxml.ns import qn

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\vml_list.txt",
    "w", encoding="utf-8", newline="\n")

VML = "{urn:schemas-microsoft-com:vml}"
PATH = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"
doc = Document(PATH)

for i, p in enumerate(doc.paragraphs):
    picts = p._p.findall('.//' + qn('w:pict'))
    if not picts:
        continue
    print(f"P{i}: {p.text!r}")
    for j, pict in enumerate(picts):
        groups = pict.findall('.//' + VML + 'group')
        print(f"  pict{j}: groups={len(groups)}")
        for group in groups:
            print("    group style:", group.get('style'))
            print("    coordsize:", group.get('coordsize'), "coordorigin:", group.get('coordorigin'))
            children = list(group)
            print("    children:", len(children))
            for child in children[:8]:
                tag = child.tag.split('}')[-1]
                print(f"      {tag}: style={child.get('style')!r} from={child.get('from')!r} to={child.get('to')!r}")
            if len(children) > 8:
                print("      ...")
