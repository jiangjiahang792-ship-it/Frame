# -*- coding: utf-8 -*-
"""导出新增章节全文，供逐句校对。"""
import sys
from docx import Document

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\proof_text.txt",
    "w", encoding="utf-8", newline="\n")

PATH = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"
doc = Document(PATH)
start = next(i for i, p in enumerate(doc.paragraphs) if p.text.startswith("11  镜头"))
for i in range(start, len(doc.paragraphs)):
    text = doc.paragraphs[i].text
    if text.strip():
        print(f"{i:03d}\t{text}")

print("\n=== 新增表格 ===")
for ti in range(len(doc.tables) - 3, len(doc.tables)):
    print(f"\n[T{ti}]")
    for row in doc.tables[ti].rows:
        print(" | ".join(c.text for c in row.cells))
