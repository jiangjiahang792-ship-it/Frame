# -*- coding: utf-8 -*-
"""核对新增章节的段落、表格和结尾结构。"""
import sys
from docx import Document
from docx.oxml.ns import qn

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\verify_out.txt",
    "w", encoding="utf-8", newline="\n")

PATH = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"
doc = Document(PATH)
print("paragraphs:", len(doc.paragraphs), "tables:", len(doc.tables))
start = next(i for i, p in enumerate(doc.paragraphs) if p.text.startswith("11  镜头"))
for i in range(start, len(doc.paragraphs)):
    p = doc.paragraphs[i]
    print(f"P{i:03d} style={p.style.name!r} text={p.text!r}")

print("\n=== 新增表格 ===")
for ti in range(len(doc.tables) - 3, len(doc.tables)):
    t = doc.tables[ti]
    print(f"T{ti}: rows={len(t.rows)} cols={len(t.columns)}")
    for row in t.rows:
        print("  ", [c.text for c in row.cells])

print("\n=== 文档末尾 body 子元素 ===")
for el in list(doc.element.body)[-8:]:
    print(el.tag, el.xml[:200].replace("\n", " "))

print("\n=== 标题页版本信息 ===")
for row in doc.tables[0].rows:
    print([c.text for c in row.cells])
