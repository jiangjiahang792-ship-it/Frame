# -*- coding: utf-8 -*-
"""在 FAKRA 视觉检测 SOP 末尾新增镜头、相机维护与更换章节。"""
from copy import deepcopy
from pathlib import Path
import re

from docx import Document
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

SRC = Path(r"C:\Users\34652\Desktop\ASTSOP\交付文档\TDJS-Vision_FAKRA视觉检测SOP_V1.0版.docx")
OUT = Path(r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\TDJS-Vision_FAKRA视觉检测SOP_V1.0版_镜头相机维护与更换.docx")

XML_SPACE = "{http://www.w3.org/XML/1998/namespace}space"

doc = Document(SRC)
body = doc.element.body
sect_pr = body.sectPr

# 同步开头的说明和章节导览，补充新增的第11章。
intro = next(p for p in doc.paragraphs if p.text.startswith("本指导书说明FAKRA"))
intro.text = (
    "本指导书说明FAKRA五工位视觉系统的检测内容、结果查看、手动调参、一键学习、日常操作及镜头相机维护。"
    "适用于设备操作人员、调试人员和维护人员。"
)
overview = next(p for p in doc.paragraphs if p.text.startswith("第1—5章"))
overview.text = (
    "第1—5章：五个工位的检测效果、检测项与技术说明。\n"
    "第6—7章：手动调参入口、参数调整与保存。\n"
    "第8章：一键学习及适用范围。\n"
    "第9—10章：日常运行、异常处理与维护。\n"
    "第11章：镜头及相机的损伤确认、清洁方法及相机更换后的调整。"
)

# 复用现有段落和表格的格式，避免新增内容与正文样式不一致。
h1_template = next(p for p in doc.paragraphs if p.text == "10  异常处理与日常维护")
h2_template = next(p for p in doc.paragraphs if p.text == "日常维护")
body_template = next(p for p in doc.paragraphs if p.text.startswith("每班检查镜头、棱镜和照明表面"))
table3_template = doc.tables[4]   # 6 行 3 列，表头浅灰底
table2_template = doc.tables[20]  # 9 行 2 列，表头浅灰底


def clone_paragraph(template, text):
    """复制段落样式和首个文本 run 的字体格式，再替换为指定文字。"""
    paragraph = deepcopy(template._p)
    for run in paragraph.findall(qn("w:r")):
        paragraph.remove(run)
    run = OxmlElement("w:r")
    if template.runs and template.runs[0]._r.rPr is not None:
        run.append(deepcopy(template.runs[0]._r.rPr))
    text_node = OxmlElement("w:t")
    text_node.set(XML_SPACE, "preserve")
    text_node.text = text
    run.append(text_node)
    paragraph.append(run)
    return paragraph


def set_cell_text(cell_element, text):
    """保留单元格段落和字体格式，替换单元格文字。"""
    paragraphs = cell_element.findall(qn("w:p"))
    template_paragraph = paragraphs[0]
    paragraph_properties = template_paragraph.find(qn("w:pPr"))
    run_properties = None
    for run in template_paragraph.findall(qn("w:r")):
        found = run.find(qn("w:rPr"))
        if found is not None:
            run_properties = found
            break
    for paragraph in paragraphs:
        cell_element.remove(paragraph)

    paragraph = OxmlElement("w:p")
    if paragraph_properties is not None:
        paragraph.append(deepcopy(paragraph_properties))
    run = OxmlElement("w:r")
    if run_properties is not None:
        run.append(deepcopy(run_properties))
    text_node = OxmlElement("w:t")
    text_node.set(XML_SPACE, "preserve")
    text_node.text = text
    run.append(text_node)
    paragraph.append(run)
    cell_element.append(paragraph)


def build_table(template, rows, widths):
    """按现有表格模板生成指定行列和列宽的新表格。"""
    table = deepcopy(template._tbl)
    all_rows = table.findall(qn("w:tr"))
    header_row = all_rows[0]
    body_row_template = deepcopy(all_rows[1])
    for row in all_rows[1:]:
        table.remove(row)

    for cell, text in zip(header_row.findall(qn("w:tc")), rows[0]):
        set_cell_text(cell, text)
    for row_data in rows[1:]:
        row = deepcopy(body_row_template)
        for cell, text in zip(row.findall(qn("w:tc")), row_data):
            set_cell_text(cell, text)
        table.append(row)

    grid = table.find(qn("w:tblGrid"))
    for grid_column, width in zip(grid.findall(qn("w:gridCol")), widths):
        grid_column.set(qn("w:w"), str(width))
    for row in table.findall(qn("w:tr")):
        for cell, width in zip(row.findall(qn("w:tc")), widths):
            cell_width = cell.find(qn("w:tcPr")).find(qn("w:tcW"))
            cell_width.set(qn("w:w"), str(width))
    return table


def append_paragraph(template, text, page_break=False):
    """在正文末尾、节属性之前追加一个段落，可按需从新页开始。"""
    paragraph = clone_paragraph(template, text)
    if page_break:
        from docx.text.paragraph import Paragraph
        Paragraph(paragraph, body).paragraph_format.page_break_before = True
    sect_pr.addprevious(paragraph)


def append_table(template, rows, widths):
    """在正文末尾追加表格，并补一个空段与后续内容分隔。"""
    sect_pr.addprevious(build_table(template, rows, widths))
    sect_pr.addprevious(clone_paragraph(body_template, ""))


# 第 11 章：镜头、相机维护与更换
append_paragraph(h1_template, "11  镜头、相机维护与更换")
append_paragraph(
    body_template,
    "镜头、相机、棱镜及照明光源属于精密成像部件。维护、清洁和更换必须在停机、停止触发并切断相机及光源电源后进行，由经过培训的人员按本章操作。操作前保存当前方案和图像，操作后使用合格与不合格样件重新点检。",
)
append_paragraph(
    body_template,
    "本章适用于工位1—5的2D相机、镜头、棱镜、接圈、照明出光窗及连接线缆；不包含相机内部拆解、镜头光学校正和传感器更换。",
)

append_paragraph(h2_template, "11.1  镜头及相机的损伤确认")
append_paragraph(
    body_template,
    "每班开机前和每次清洁前，先在不拆卸状态下检查外观和成像。检查镜头、棱镜时用手电从侧面照射，观察表面和镀膜；不得用手指触摸镜片，不得用嘴吹气。",
)
append_table(
    table3_template,
    [
        ("检查部位", "损伤或异常表现", "处理"),
        ("镜头前镜片、棱镜表面", "裂纹、崩边、划痕、镀膜脱落、雾化、霉斑、胶痕或油污", "裂纹、崩边或镀膜大面积脱落：停止使用并更换；浮尘和轻微油污：按11.2清洁。"),
        ("镜头筒、调焦环、锁紧螺钉", "松动、变形、刻度移位、锁紧失效", "重新锁紧并复核焦距；变形、螺纹损伤或无法锁紧：更换镜头。"),
        ("镜头座、接圈、棱镜座", "松动、偏斜、裂纹、胶层开裂、垫片缺失", "按原位置重新固定并复核视场；裂纹、无法复位或缺少垫片：更换并重新调整。"),
        ("光源出光窗、照明镜头", "积尘、油污、划痕、发黄、裂纹", "按11.2清洁；裂纹或发黄影响亮度时更换。"),
        ("相机外壳、散热面", "变形、裂纹、进水、异常发热、异味", "立即停机断电，更换或送修；不得带故障继续运行。"),
        ("网口、IO接口及线缆", "针脚弯曲、氧化、锁扣损坏、线缆外皮破损或折痕", "更换线缆；接口损坏时送修或更换相机；重新插接后确认锁扣到位。"),
        ("图像质量", "固定黑点、亮斑、局部模糊、鬼影、条纹、偏色、曝光跳动", "先按11.2清洁；清洁后仍存在时按下面方法判断来源，必要时更换。"),
    ],
    [2500, 3200, 3939],
)
append_paragraph(
    body_template,
    "图像缺陷来源判断（由维修人员执行）：清洁后缺陷位置不随镜头旋转、只随相机移动，通常位于相机传感器保护玻璃或相机内部；随镜头旋转而移动，通常位于镜头或棱镜表面；随产品位置变化，则为产品表面污染、反光或异物。传感器保护玻璃不得由操作人员自行擦拭，应由维修人员处理。",
)
append_paragraph(
    body_template,
    "发现裂纹、崩边、镀膜起皮、霉斑或固定成像缺陷时，立即停止该工位检测，挂“停用”标识，记录工位、现象和图像；不得通过关闭检测项、扩大公差或降低灵敏度掩盖成像问题。",
)

append_paragraph(h2_template, "11.2  清洁方法", page_break=True)
append_paragraph(body_template, "清洁工具和材料要求如下，禁止使用未确认的清洁剂和易掉屑的材料。")
append_table(
    table2_template,
    [
        ("工具或材料", "要求"),
        ("洗耳球或手动吹气球", "用于吹掉浮尘；不得使用含油、含水或含推进剂的压缩空气罐直吹镜片。"),
        ("无尘镜头纸、无尘布", "不掉屑、无研磨颗粒；一次一张，脏后立即更换，不得重复使用。"),
        ("镜头清洁液", "使用镜头厂家认可的清洁液；厂家无明确说明时可用无水乙醇或异丙醇；禁止丙酮、香蕉水、强酸强碱和含研磨剂的清洁剂。"),
        ("软毛刷或镜头笔", "仅用于吹不掉的浮尘；刷毛必须干净，轻轻扫过，不得按压。"),
        ("手电、放大镜、无尘手套", "用于侧光检查和防止指纹；操作前消除静电，不得用手直接接触镜片。"),
    ],
    [2800, 6838],
)
append_paragraph(body_template, "清洁步骤：")
append_paragraph(body_template, "1. 停止检测和取流，停止触发，切断相机电源，等待相机和光源冷却；保存当前图像和参数，标记调焦环和光圈位置。")
append_paragraph(body_template, "2. 镜头朝下倾斜，用洗耳球从镜片中心向外吹掉浮尘；不得用嘴吹，不得用压缩空气罐近距离直吹。")
append_paragraph(body_template, "3. 用手电侧光检查。仍有浮尘时，用干净软毛刷轻扫；刷不掉的污点进入下一步，不得干擦。")
append_paragraph(body_template, "4. 取一张镜头纸，折成三角，滴2～3滴清洁液在纸上；不得把清洁液直接滴在镜片或棱镜上。")
append_paragraph(body_template, "5. 圆形镜片从中心向外螺旋轻擦，棱镜沿同一方向轻擦；擦到边缘时提起镜头纸，脏了立即换纸。不得来回用力摩擦，不得用同一面反复擦。")
append_paragraph(body_template, "6. 油污或指纹较重时，用新镜头纸蘸少量清洁液重复第5步；不得浸泡镜片，不得用指甲或硬物刮。")
append_paragraph(body_template, "7. 清洁后用侧光检查无条纹、雾状残留和纤维；等待清洁液完全挥发后再通电。必要时用干净、干燥的镜头纸轻扫边缘。")
append_paragraph(body_template, "8. 相机外壳、支架、线缆及光源外壳用微湿无尘布擦拭；光源出光窗按镜头方法轻擦。禁止液体进入接缝和接口。接口用干燥无尘布擦净，完全干燥后再连接。")
append_paragraph(body_template, "9. 装机后核对曝光时间、增益和焦距未变，拍摄标准样件，检查画面四角清晰度、亮度均匀性和有无新增黑点；再按9.1第4条进行样件点检。")
append_paragraph(body_template, "清洁时机与限制：")
append_paragraph(
    body_template,
    "每班开机前检查一次；粉尘、油雾较多或换型后增加一次。只有可见污染或成像异常时才清洁，不得频繁擦拭。清洁后必须重新点检并记录；清洁无效时按11.1处理，不得继续生产。",
)
append_paragraph(
    body_template,
    "禁止拆开镜头、相机或棱镜组件；禁止用纸巾、棉签、衣服擦拭镜片；禁止向镜片哈气后擦拭。",
)

append_paragraph(h2_template, "11.3  相机更换时的调整方法", page_break=True)
append_paragraph(
    body_template,
    "只有确认相机硬件故障、无法修复或原型号停产后才更换。更换由设备维护人员执行，操作人员配合，质量人员确认首件。新相机应与原相机在分辨率、像元尺寸、传感器尺寸、镜头接口、快门类型、触发/IO能力和光谱响应上兼容；不同型号不能只靠修改参数替代。",
)
append_table(
    table2_template,
    [
        ("更换前必须记录的项目", "要求"),
        ("自定义名称", "必须与更换前完全一致。方案按“自定义名称”绑定相机，改名后图像源会找不到相机。"),
        ("相机型号、分辨率、像元尺寸", "原则上使用同型号；不同型号需重新确认靶面、视场、放大倍率和标定系数，并重新验证。"),
        ("镜头、接圈、工作距离、光圈位置", "保持原规格和安装距离；记录光圈开度、垫片位置及滤光片或偏振片方向，不得通过改变工作距离弥补焦距差异。"),
        ("曝光、增益、像素格式", "记录原值；新相机响应不同时重新整定。黑白/彩色、像素格式和白平衡必须与方案一致。"),
        ("触发模式、触发源、触发极性", "与PLC、光源和实际接线一致；常用硬触发为Line0，具体以设备接线和方案设置为准。"),
        ("安装方向、视角、棱镜位置", "拆装前做标记；装回后方向、角度和视场应与原来一致，不得装反或漏装垫片。"),
        ("IP地址、子网、包大小", "网络相机的新IP应与原相机同网段且不冲突；优先沿用原IP，避免软件和PLC配置失效。"),
        ("标定系数、换算系数", "记录原值；镜头、相机、接圈或工作距离变化后必须重新标定，不能沿用旧系数。"),
    ],
    [3200, 6438],
)
append_paragraph(body_template, "更换与调整步骤：")
append_paragraph(body_template, "1. 停止生产，停止取流和触发，关闭视觉软件，断开相机电源（PoE供电时关闭对应交换机端口）、网线和IO线；佩戴防静电手环，准备同型号相机和镜头。")
append_paragraph(body_template, "2. 拆卸前标记相机方向、镜头位置和垫片；先拆线缆再拆相机。镜头、接圈和棱镜尽量整体拆下，拆下后立即给镜头和相机接口加盖。")
append_paragraph(body_template, "3. 安装新相机：按原方向和垫片位置装回，螺钉对角均匀拧紧，保证安装面贴合、无偏斜；接回网线和IO线，确认锁扣到位。")
append_paragraph(body_template, "4. 上电并在“相机管理”中搜索新相机；添加时“自定义名称”填写原名称，确认型号、序列号和IP，连接后检查取流、分辨率和像素格式。")
append_paragraph(body_template, "5. 打开原方案，确认对应图像源节点已绑定新相机；核对曝光时间、增益、触发模式、触发源和触发极性，保存后重新连接或运行，由方案写入相机。")
append_paragraph(body_template, "6. 调整亮度：先确认光圈开度与原位置一致并锁紧。在相机管理的实时调试画面中，用“亮度判定”调整曝光时间和增益，避免过曝或欠曝；调整后点击“同步亮度到流程”，再保存方案。")
append_paragraph(body_template, "7. 调整焦距：用“清晰度判定”或放大画面观察检测部位边缘，先中心后四角，锁紧镜头螺钉。必须先确认亮度，再调整焦距。")
append_paragraph(body_template, "8. 核对视场：用标准样件检查检测区域、产品位置和各视角画面；若图像旋转、偏移或棱镜视场不对，调整相机安装方向或角度，不随意修改ROI、模板和检测项；确需修改时按参数变更流程记录并验证。")
append_paragraph(body_template, "9. 标定与换算：同型号、同镜头、同工作距离时，核对原换算系数并用标准件复核尺寸；更换镜头、接圈、工作距离或不同型号相机时，使用标定件重新标定，更新像素当量和换算系数。")
append_paragraph(body_template, "10. 触发与通信：先手动触发或软件触发测试图像，再切换硬触发；确认PLC触发、光源同步、结果反馈、图像保存和日志正常，连续取图无丢帧。")
append_paragraph(body_template, "11. 验证与放行：用合格样件连续检测不少于3次，结果应稳定；用各检测项对应的不合格样件确认能判定为NG；与更换前测量值对比，偏差应在工艺允许范围内；AI项目不得因图像变化出现误判。")
append_paragraph(body_template, "12. 记录与归档：填写更换日期、工位、旧/新相机型号与序列号、镜头、曝光时间、增益、焦距位置、标定系数、验证结果和操作人；更新设备台账并保存方案。未完成验证不得投入生产。")
append_paragraph(
    body_template,
    "若新相机型号、分辨率或光谱响应与原相机不同，除上述步骤外，还应重新确认镜头视场、AI模型输入和颜色阈值；必要时重新采集样本并验证模型，不得仅复制旧参数放行。",
)
append_paragraph(
    body_template,
    "不得用一键学习掩盖焦距、亮度或视场问题。一键学习只用于样本更新，不能替代光学调整、标定和样件验证。",
)
append_paragraph(
    body_template,
    "更换后的首件按现场质量流程确认，首班增加点检频次；若方案提示相机离线，依次检查自定义名称是否一致、相机是否已添加到当前方案、IP是否冲突、网线和触发线是否插好，不要重复添加同名相机。",
)

# 原文档的 VML 组合图缺少 coordsize，Word/WPS 会把图片和标注线按错误比例缩放。
# 按组合图高度补回 1000×高度 的坐标系，保证图片、红框和箭头使用同一套坐标。
for group in doc.element.body.iter("{urn:schemas-microsoft-com:vml}group"):
    style = group.get("style") or ""
    height_match = re.search(r"height:([0-9.]+)pt", style)
    if not height_match:
        continue
    group.set("coordsize", f"1000,{round(float(height_match.group(1)) / 0.48)}")
    group.set("coordorigin", "0,0")

# 图1的红色指示箭头原先用 style 包围盒加 flip:x 描述，Word/WPS 会把它放大成横跨页面的巨箭头。
# 改成 VML 标准的 from/to 坐标，箭头与图片、文本框共用组合图坐标系。
first_group = next(doc.element.body.iter("{urn:schemas-microsoft-com:vml}group"))
first_line = first_group.find("{urn:schemas-microsoft-com:vml}line")
if first_line is not None:
    first_line.attrib.pop("style", None)
    first_line.set("from", "510,335")
    first_line.set("to", "300,410")

# 将“4”尺寸的左基准从凸台右边缘移到左边缘，替换图内嵌图片。
edited_inner = Path(r"D:\MyCode\PublicWook\TDJS-Vision\.sop-edit\extracted\inner_conductor_edited.png")
caption = next(p for p in doc.paragraphs if p.text.strip() == "检测位置图  内导体压接后的尺寸位置")
figure_element = caption._p.getprevious()
while figure_element is not None and not figure_element.findall(".//" + qn("a:blip")):
    figure_element = figure_element.getprevious()
if figure_element is None:
    raise RuntimeError("未找到内导体尺寸图")
blip = figure_element.find(".//" + qn("a:blip"))
image_rid = blip.get(qn("r:embed"))
doc.part.related_parts[image_rid]._blob = edited_inner.read_bytes()

doc.save(OUT)
print(OUT)
