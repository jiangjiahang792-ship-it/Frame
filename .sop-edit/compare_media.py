# -*- coding: utf-8 -*-
"""核对原文件与修改文件的图片资源，确认没有丢失或替换。"""
import hashlib
import sys
from docx import Document

sys.stdout = open(
    r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\media_compare.txt",
    "w", encoding="utf-8", newline="\n")

OLD = r"C:\Users\34652\Desktop\ASTSOP\交付文档\TDJS-Vision_FAKRA视觉检测SOP_V1.0版.docx"
NEW = r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx"

for label, path in (("OLD", OLD), ("NEW", NEW)):
    doc = Document(path)
    print(f"=== {label} ===")
    print("inline_shapes:", len(doc.inline_shapes))
    images = []
    for part in doc.part.package.parts:
        if part.content_type.startswith("image/"):
            blob = part.blob
            images.append((part.partname, len(blob), hashlib.sha256(blob).hexdigest(), part.content_type))
    print("image_parts:", len(images))
    for item in sorted(images):
        print(item)
    print()
