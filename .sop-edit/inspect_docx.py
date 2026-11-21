# -*- coding: utf-8 -*-
"""打印 SOP 文档结构，便于定位末尾章节和现有排版样式。"""
import sys
from docx import Document

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\inspect_out.txt",
    "w", encoding="utf-8", newline="\n")
from docx.table import Table
from docx.text.paragraph import Paragraph

SRC = r"C:\Users\34652\Desktop\ASTSOP\交付文档\TDJS-Vision_FAKRA视觉检测SOP_V1.0版.docx"

doc = Document(SRC)

print("=== 文档节 ===")
for i, section in enumerate(doc.sections):
    print(i, "页面", section.page_width, section.page_height,
          "边距", section.left_margin, section.right_margin,
          section.top_margin, section.bottom_margin)

print("\n=== 段落与表格（按正文顺序）===")
body = doc.element.body
p_index = 0
t_index = 0
for child in body.iterchildren():
    if child.tag.endswith('}p'):
        p = Paragraph(child, doc)
        text = p.text.replace("\n", "\\n")
        print(f"P{p_index:03d} style={p.style.name!r} align={p.alignment} text={text!r}")
        p_index += 1
    elif child.tag.endswith('}tbl'):
        tbl = Table(child, doc)
        print(f"T{t_index:03d} rows={len(tbl.rows)} cols={len(tbl.columns)}")
        for r, row in enumerate(tbl.rows):
            cells = [c.text.replace("\n", "\\n") for c in row.cells]
            print(f"    R{r}: {cells}")
        t_index += 1
    elif child.tag.endswith('}sectPr'):
        print("--- sectPr ---")

print("\n=== 样式 ===")
for style in doc.styles:
    if style.type is not None and style.name in (
        'Normal', 'Heading 1', 'Heading 2', 'Heading 3', 'Title',
        'List Paragraph', 'Table Grid'):
        print(style.name, style.type, style.font.name, style.font.size)

print("\n=== 页眉页脚 ===")
for i, section in enumerate(doc.sections):
    for name in ('header', 'footer', 'first_page_header', 'first_page_footer'):
        part = getattr(section, name)
        texts = [p.text for p in part.paragraphs if p.text.strip()]
        if texts:
            print(i, name, texts)
