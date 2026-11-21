# -*- coding: utf-8 -*-
"""查看目标段落与表格的字体、间距、边框等格式细节。"""
import sys
from docx import Document
from docx.shared import Pt

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\format_out.txt",
    "w", encoding="utf-8", newline="\n")

SRC = r"C:\Users\34652\Desktop\ASTSOP\交付文档\TDJS-Vision_FAKRA视觉检测SOP_V1.0版.docx"
doc = Document(SRC)


def fmt_para(p):
    pf = p.paragraph_format
    print(f"  style={p.style.name!r} align={p.alignment}")
    print(f"  first_line={pf.first_line_indent} left={pf.left_indent} right={pf.right_indent}")
    print(f"  before={pf.space_before} after={pf.space_after} line={pf.line_spacing} rule={pf.line_spacing_rule}")
    print(f"  keep_next={pf.keep_with_next} page_break={pf.page_break_before}")
    for i, r in enumerate(p.runs):
        print(f"  run{i}: text={r.text!r} font={r.font.name!r} east={r._element.rPr.rFonts.get('{http://schemas.openxmlformats.org/wordprocessingml/2006/main}eastAsia') if r._element.rPr is not None and r._element.rPr.rFonts is not None else None}")
        print(f"        size={r.font.size} bold={r.font.bold} italic={r.font.italic} color={r.font.color.rgb if r.font.color and r.font.color.rgb else None}")


print("=== P189 Heading1 9 日常运行 ===")
fmt_para(doc.paragraphs[189])
print("=== P190 Heading2 9.1 ===")
fmt_para(doc.paragraphs[190])
print("=== P191 body ===")
fmt_para(doc.paragraphs[191])
print("=== P196 body ===")
fmt_para(doc.paragraphs[196])
print("=== P203 Heading1 10 ===")
fmt_para(doc.paragraphs[203])
print("=== P207 Heading2 日常维护 ===")
fmt_para(doc.paragraphs[207])
print("=== P208 body ===")
fmt_para(doc.paragraphs[208])
print("=== P211 body ===")
fmt_para(doc.paragraphs[211])

print("\n=== Table T020 日常维护 ===")
t = doc.tables[20]
print("style:", t.style.name if t.style else None, "autofit:", t.autofit)
print("alignment:", t.alignment)
print("widths:", [c.width for c in t.columns])
for ri, row in enumerate(t.rows):
    print("row", ri, "height", row.height)
    for ci, cell in enumerate(row.cells):
        print(" cell", ci, "width", cell.width, "valign", cell.vertical_alignment)
        for p in cell.paragraphs:
            print("   cellp:", p.text)
            print("   pPr:", p._p.pPr.xml if p._p.pPr is not None else None)
            for r in p.runs:
                print("    rPr:", r._r.rPr.xml if r._r.rPr is not None else None)

print("\n=== T017 params table ===")
t = doc.tables[17]
print("style:", t.style.name, "autofit:", t.autofit, "widths:", [c.width for c in t.columns])
for ri, row in enumerate(t.rows[:2]):
    for ci, cell in enumerate(row.cells):
        print(" cell", ri, ci, "width", cell.width)
        for p in cell.paragraphs:
            print("   pPr:", p._p.pPr.xml if p._p.pPr is not None else None)
            for r in p.runs:
                print("    rPr:", r._r.rPr.xml if r._r.rPr is not None else None)

print("\n=== 文档默认字体 ===")
styles_el = doc.styles.element
print(styles_el.xml[:3000])
