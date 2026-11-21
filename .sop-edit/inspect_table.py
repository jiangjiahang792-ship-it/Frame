# -*- coding: utf-8 -*-
"""输出表格 XML 结构，便于复制现有表格样式。"""
import sys
from docx import Document

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\table_xml.txt",
    "w", encoding="utf-8", newline="\n")

SRC = r"C:\Users\34652\Desktop\ASTSOP\交付文档\TDJS-Vision_FAKRA视觉检测SOP_V1.0版.docx"
doc = Document(SRC)
for idx in (4, 20):
    t = doc.tables[idx]
    print(f"===== TABLE {idx} =====")
    print(t._tbl.tblPr.xml)
    print("--- first row trPr ---")
    print(t.rows[0]._tr.trPr.xml if t.rows[0]._tr.trPr is not None else None)
    print("--- first row cell tcPr ---")
    print(t.rows[0].cells[0]._tc.tcPr.xml)
    print("--- body row trPr ---")
    print(t.rows[1]._tr.trPr.xml if t.rows[1]._tr.trPr is not None else None)
    print("--- body row cell tcPr ---")
    print(t.rows[1].cells[0]._tc.tcPr.xml)
    print("--- grid ---")
    print(t._tbl.tblGrid.xml)
    print()
