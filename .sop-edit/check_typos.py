# -*- coding: utf-8 -*-
"""对新增章节做常见错别字、重复字和标点检查。"""
import re
import sys
from docx import Document

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\typo_check.txt",
    "w", encoding="utf-8", newline="\n")

PATH = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"
doc = Document(PATH)
start = next(i for i, p in enumerate(doc.paragraphs) if p.text.startswith("11  镜头"))

texts = []
for i in range(start, len(doc.paragraphs)):
    if doc.paragraphs[i].text.strip():
        texts.append((f"P{i}", doc.paragraphs[i].text))
for ti in range(len(doc.tables) - 3, len(doc.tables)):
    for ri, row in enumerate(doc.tables[ti].rows):
        for ci, cell in enumerate(row.cells):
            texts.append((f"T{ti}R{ri}C{ci}", cell.text))

patterns = {
    "重复标点": r"[，。；：、！？]{2,}",
    "重复字": r"(的的|了了|是是|在在|与与|和和|将将|已已|不不|中中|为为|所所|要要|可可以|能能)",
    "常见别字": r"(其它|帐目|帐号|按装|即使|既使|以经|已后|再做|在次|反应时间|磨擦|振動|振动|园形|幅面|截止目前)",
    "可疑搭配": r"(干净干|带病|拍标准|相机传感器口|判NG|会掉屑|关闭触发|释放静电)",
    "半角标点": r"[,;:!?]",
    "多余空格": r"  +",
}

print("=== 检查结果 ===")
for name, pattern in patterns.items():
    print(f"\n[{name}]")
    found = False
    for loc, text in texts:
        for m in re.finditer(pattern, text):
            found = True
            s = max(0, m.start() - 20)
            e = min(len(text), m.end() + 20)
            print(f"{loc}: ...{text[s:e]}...")
    if not found:
        print("无")

print("\n=== 逐条文本 ===")
for loc, text in texts:
    print(f"{loc}\t{text}")
