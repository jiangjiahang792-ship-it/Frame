# -*- coding: utf-8 -*-
"""对比原文件与修改文件，确认只改动了预期内容。"""
import sys
from docx import Document

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\compare_out.txt",
    "w", encoding="utf-8", newline="\n")

OLD = r"C:\Users\34652\Desktop\ASTSOP\交付文档\TDJS-Vision_FAKRA视觉检测SOP_V1.0版.docx"
NEW = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"

old = Document(OLD)
new = Document(NEW)

print("old paragraphs/tables/inline_shapes:", len(old.paragraphs), len(old.tables), len(old.inline_shapes))
print("new paragraphs/tables/inline_shapes:", len(new.paragraphs), len(new.tables), len(new.inline_shapes))

changed = []
for i, (a, b) in enumerate(zip(old.paragraphs, new.paragraphs)):
    if a.text != b.text:
        changed.append((i, a.text, b.text))
print("\n=== 原有段落文字变化 ===")
for i, a, b in changed:
    print(f"P{i}:")
    print("  old:", repr(a))
    print("  new:", repr(b))

print("\n=== 原有表格文字变化 ===")
for ti, (ta, tb) in enumerate(zip(old.tables, new.tables)):
    old_rows = [[c.text for c in r.cells] for r in ta.rows]
    new_rows = [[c.text for c in r.cells] for r in tb.rows]
    if old_rows != new_rows:
        print("T", ti)
        print("  old:", old_rows)
        print("  new:", new_rows)

print("\n=== 新增段落数量 ===", len(new.paragraphs) - len(old.paragraphs))
print("=== 新增表格数量 ===", len(new.tables) - len(old.tables))
