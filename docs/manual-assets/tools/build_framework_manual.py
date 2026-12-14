"""将结构化的 TDJS-Vision 用户手册章节排版为可检索 PDF。"""

from __future__ import annotations

import html
import io
import json
from pathlib import Path

from PIL import Image as PilImage, ImageDraw, ImageFont
from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER, TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    BaseDocTemplate,
    Flowable,
    Frame,
    Image,
    KeepTogether,
    PageBreak,
    PageTemplate,
    Paragraph,
    Spacer,
    Table,
    TableStyle,
)
from reportlab.platypus.tableofcontents import TableOfContents


# 路径只服务于文档构建，不写入客户可见正文。
REPO_ROOT = Path(__file__).resolve().parents[3]
CONTENT_PATH = REPO_ROOT / "docs/manual-assets/framework-manual-chapters-1-3.json"
OUTPUT_PATH = REPO_ROOT / "outputs/TDJS-Vision软件用户手册_第1-3章_试阅稿.pdf"
PAGE_WIDTH, PAGE_HEIGHT = A4
LEFT_MARGIN = 57
RIGHT_MARGIN = 57
TOP_MARGIN = 79
BOTTOM_MARGIN = 61
CONTENT_WIDTH = PAGE_WIDTH - LEFT_MARGIN - RIGHT_MARGIN
INK = colors.black
MUTED = colors.HexColor("#424242")
LINE = colors.HexColor("#505050")


def register_fonts() -> None:
    """嵌入可搜索的中文字体，避免依赖客户机器安装相同字体。"""
    pdfmetrics.registerFont(TTFont("ManualBody", r"C:\Windows\Fonts\simsun.ttc", subfontIndex=0))
    pdfmetrics.registerFont(TTFont("ManualHead", r"C:\Windows\Fonts\simhei.ttf"))
    pdfmetrics.registerFontFamily(
        "ManualBody",
        normal="ManualBody",
        bold="ManualHead",
        italic="ManualBody",
        boldItalic="ManualHead",
    )


def styles() -> dict[str, ParagraphStyle]:
    """集中定义章、节、正文、图题和目录的排版规则。"""
    common = dict(fontName="ManualBody", textColor=INK, wordWrap="CJK")

    def make(name: str, **overrides) -> ParagraphStyle:
        """让具体样式覆盖通用设置，避免同名参数重复。"""
        return ParagraphStyle(name, **{**common, **overrides})

    return {
        "cover_company": make(
            "CoverCompany", fontName="ManualHead", fontSize=13, leading=20
        ),
        "cover_title": make(
            "CoverTitle", fontName="ManualHead", fontSize=28, leading=42
        ),
        "cover_subtitle": make(
            "CoverSubtitle", fontSize=16, leading=24
        ),
        "cover_meta": make(
            "CoverMeta", fontSize=12, leading=20
        ),
        "toc_title": make(
            "TocTitle", fontName="ManualHead", fontSize=22, leading=32, spaceAfter=19
        ),
        "toc_chapter": make(
            "TocChapter", fontName="ManualHead", fontSize=13, leading=21,
            leftIndent=0, firstLineIndent=0, spaceBefore=7
        ),
        "toc_section": make(
            "TocSection", fontSize=11, leading=18,
            leftIndent=16, firstLineIndent=0
        ),
        "chapter": make(
            "ManualChapter", fontName="ManualHead", fontSize=22, leading=32,
            alignment=TA_CENTER, spaceAfter=23, keepWithNext=True
        ),
        "lead": make(
            "ManualLead", fontSize=12, leading=17, spaceAfter=17
        ),
        "section": make(
            "ManualSection", fontName="ManualHead", fontSize=16, leading=23,
            spaceBefore=18, spaceAfter=9, keepWithNext=True
        ),
        "body": make(
            "ManualBody", fontSize=12, leading=17,
            spaceAfter=10, alignment=TA_LEFT
        ),
        "list": make(
            "ManualList", fontSize=12, leading=18,
            leftIndent=21, firstLineIndent=-16, spaceAfter=6
        ),
        "table_head": make(
            "ManualTableHead", fontName="ManualHead", fontSize=12, leading=18
        ),
        "table_cell": make(
            "ManualTableCell", fontSize=12, leading=18
        ),
        "note": make(
            "ManualNote", fontSize=12, leading=18
        ),
        "caption": make(
            "ManualCaption", fontSize=10.5, leading=16,
            alignment=TA_CENTER, textColor=MUTED, spaceAfter=12
        ),
    }


class ManualDocTemplate(BaseDocTemplate):
    """统一绘制页眉页脚，并为章、节建立可点击书签。"""

    def __init__(self, filename: str, title: str):
        """初始化 A4 正文版心及全篇元数据。"""
        super().__init__(
            filename,
            pagesize=A4,
            leftMargin=LEFT_MARGIN,
            rightMargin=RIGHT_MARGIN,
            topMargin=TOP_MARGIN,
            bottomMargin=BOTTOM_MARGIN,
            title=title,
            author="深圳市瞳达精视智能科技有限公司",
            pageCompression=1,
        )
        self.manual_title = title
        frame = Frame(
            LEFT_MARGIN,
            BOTTOM_MARGIN,
            CONTENT_WIDTH,
            PAGE_HEIGHT - TOP_MARGIN - BOTTOM_MARGIN,
            leftPadding=0,
            rightPadding=0,
            topPadding=0,
            bottomPadding=0,
        )
        self.addPageTemplates(PageTemplate(id="Manual", frames=frame, onPage=self.draw_page))

    def draw_page(self, canvas, doc) -> None:
        """封面不加页眉页脚，其余页面绘制轻量导航信息。"""
        if doc.page == 1:
            return
        canvas.saveState()
        canvas.setStrokeColor(LINE)
        canvas.setLineWidth(0.55)
        canvas.line(LEFT_MARGIN, PAGE_HEIGHT - 65, PAGE_WIDTH - RIGHT_MARGIN, PAGE_HEIGHT - 65)
        canvas.line(LEFT_MARGIN, 59, PAGE_WIDTH - RIGHT_MARGIN, 59)
        canvas.setFont("ManualBody", 12)
        canvas.setFillColor(INK)
        canvas.drawCentredString(PAGE_WIDTH / 2, PAGE_HEIGHT - 56, self.manual_title)
        canvas.setFont("ManualHead", 10)
        canvas.drawCentredString(PAGE_WIDTH / 2, 43, str(doc.page - 1))
        canvas.restoreState()

    def afterFlowable(self, flowable: Flowable) -> None:
        """目录页码与阅读器书签共用相同的章、节定位点。"""
        outline = getattr(flowable, "manual_outline", None)
        if outline is None:
            return
        level, title, key = outline
        self.canv.bookmarkPage(key)
        self.canv.addOutlineEntry(title, key, level=level, closed=level == 0)
        self.notify("TOCEntry", (level, title, self.page - 1, key))


def paragraph(text: str, style: ParagraphStyle) -> Paragraph:
    """将章节数据作为普通文字绘制，防止输入中的标记影响布局。"""
    return Paragraph(html.escape(text), style)


def make_table(block: dict, style_map: dict[str, ParagraphStyle]) -> Table:
    """根据列数分配宽度，并允许长表跨页重复标题行。"""
    headers = block["headers"]
    column_count = len(headers)
    if column_count == 2:
        widths = [CONTENT_WIDTH * 0.28, CONTENT_WIDTH * 0.72]
    elif column_count == 3:
        widths = [CONTENT_WIDTH * 0.17, CONTENT_WIDTH * 0.55, CONTENT_WIDTH * 0.28]
    else:
        widths = [CONTENT_WIDTH / column_count] * column_count
    data = [[paragraph(value, style_map["table_head"]) for value in headers]]
    for row in block["rows"]:
        if len(row) != column_count:
            raise ValueError(f"表格列数不一致：{row}")
        data.append([paragraph(value, style_map["table_cell"]) for value in row])
    table = Table(data, colWidths=widths, repeatRows=1, hAlign="LEFT")
    table.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, 0), colors.HexColor("#E4E4E4")),
        ("TEXTCOLOR", (0, 0), (-1, 0), INK),
        ("GRID", (0, 0), (-1, -1), 0.4, LINE),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 8),
        ("RIGHTPADDING", (0, 0), (-1, -1), 8),
        ("TOPPADDING", (0, 0), (-1, -1), 7),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 7),
    ]))
    return table


def make_note(block: dict, style_map: dict[str, ParagraphStyle]) -> Table:
    """将补充说明与正文区分，同时避免提示框中文字被裁切。"""
    label = block["label"]
    content = Paragraph(
        f'<font name="ManualHead">{html.escape(label)}　</font>'
        + html.escape(block["text"]),
        style_map["note"],
    )
    table = Table([[content]], colWidths=[CONTENT_WIDTH], hAlign="LEFT")
    table.setStyle(TableStyle([
        ("LINEABOVE", (0, 0), (-1, 0), 0.6, LINE),
        ("LINEBELOW", (0, -1), (-1, -1), 0.6, LINE),
        ("LEFTPADDING", (0, 0), (-1, -1), 0),
        ("RIGHTPADDING", (0, 0), (-1, -1), 0),
        ("TOPPADDING", (0, 0), (-1, -1), 6),
        ("BOTTOMPADDING", (0, 0), (-1, -1), 6),
    ]))
    return table


def make_image(block: dict, style_map: dict[str, ParagraphStyle]) -> KeepTogether:
    """裁出真实界面并标注按钮；图注始终跟随图片。"""
    image_path = REPO_ROOT / block["path"]
    with PilImage.open(image_path) as source:
        crop = block.get("crop")
        if crop:
            if not (0 <= crop[0] < crop[2] <= source.width and 0 <= crop[1] < crop[3] <= source.height):
                raise ValueError(f"截图裁剪超出实际尺寸：{image_path}")
            source = source.crop(tuple(crop))
        source = source.convert("RGB")
        draw = ImageDraw.Draw(source)
        for box in block.get("redactions", []):
            if not (0 <= box[0] < box[2] <= source.width and 0 <= box[1] < box[3] <= source.height):
                raise ValueError(f"遮盖区域超出截图尺寸：{image_path}")
            draw.rectangle(tuple(box), fill="white")
        if block.get("callouts"):
            source_width, source_height = source.size
            annotated = PilImage.new("RGB", (source_width, source_height + 32), "white")
            annotated.paste(source, (0, 0))
            source = annotated
            draw = ImageDraw.Draw(source)
            marker_font = ImageFont.truetype(r"C:\Windows\Fonts\arialbd.ttf", 19)
            for marker in block["callouts"]:
                box = marker["box"]
                if not (0 <= box[0] < box[2] <= source_width and 0 <= box[1] < box[3] <= source_height):
                    raise ValueError(f"标注区域超出截图尺寸：{image_path}")
                draw.rectangle(tuple(box), outline="#C9252D", width=3)
                badge_center = (box[0] + box[2]) / 2
                badge = (badge_center - 12, source_height + 4, badge_center + 12, source_height + 28)
                draw.ellipse(badge, fill="#C9252D")
                draw.text(((badge[0] + badge[2]) / 2, (badge[1] + badge[3]) / 2),
                          str(marker["number"]), font=marker_font, fill="white", anchor="mm")
        image_buffer = io.BytesIO()
        source.save(image_buffer, format="PNG")
        source_width, source_height = source.size
    image_buffer.seek(0)
    display_width = min(CONTENT_WIDTH, block.get("max_width", CONTENT_WIDTH))
    display_height = display_width * source_height / source_width
    if display_height > 250:
        display_height = 250
        display_width = display_height * source_width / source_height
    figure = Image(image_buffer, width=display_width, height=display_height, hAlign="CENTER")
    figure._image_buffer = image_buffer
    caption = paragraph(block["caption"], style_map["caption"])
    return KeepTogether([Spacer(1, 8), figure, Spacer(1, 5), caption])


def add_block(story: list, block: dict, style_map: dict[str, ParagraphStyle]) -> None:
    """将受控的章节块转换为 PDF 元素。"""
    block_type = block["type"]
    if block_type == "paragraph":
        story.append(paragraph(block["text"], style_map["body"]))
    elif block_type == "list":
        for index, item in enumerate(block["items"], start=1):
            story.append(paragraph(f"{index}. {item}", style_map["list"]))
    elif block_type == "table":
        story.extend([make_table(block, style_map), Spacer(1, 12)])
    elif block_type == "note":
        story.extend([make_note(block, style_map), Spacer(1, 12)])
    elif block_type == "image":
        story.append(make_image(block, style_map))
    else:
        raise ValueError(f"未知章节块类型：{block_type}")


def build_story(content: dict, style_map: dict[str, ParagraphStyle]) -> list:
    """构建封面、可点击目录以及按章节分页的正文。"""
    story: list = [
        Spacer(1, 31),
        paragraph(content["company"], style_map["cover_company"]),
        Spacer(1, 170),
        paragraph(content["title"], style_map["cover_title"]),
        Spacer(1, 15),
        paragraph(content["subtitle"], style_map["cover_subtitle"]),
        Spacer(1, 26),
        paragraph(f'适用程序：{content["product_version"]}', style_map["cover_meta"]),
        paragraph(f'编写日期：{content["document_date"]}', style_map["cover_meta"]),
        Spacer(1, 120),
        make_note({"label": "说明", "text": content["scope_note"]}, style_map),
        PageBreak(),
        paragraph("目录", style_map["toc_title"]),
    ]
    toc = TableOfContents()
    toc.levelStyles = [style_map["toc_chapter"], style_map["toc_section"]]
    story.extend([toc, PageBreak()])

    for chapter_index, chapter in enumerate(content["chapters"]):
        if chapter_index:
            story.append(PageBreak())
        chapter_title = f'第 {chapter["number"]} 章　{chapter["title"]}'
        heading = paragraph(chapter_title, style_map["chapter"])
        heading.manual_outline = (0, chapter_title, f'chapter-{chapter["number"]}')
        story.extend([heading, paragraph(chapter["lead"], style_map["lead"])])
        for section in chapter["sections"]:
            if section.get("page_break_before"):
                story.append(PageBreak())
            section_title = f'{section["number"]}　{section["title"]}'
            section_heading = paragraph(section_title, style_map["section"])
            section_heading.manual_outline = (1, section_title, f'section-{section["number"]}')
            story.append(section_heading)
            for block in section["blocks"]:
                add_block(story, block, style_map)
    return story


def main() -> None:
    """核对章节顺序并生成可供逐章扩写的阶段稿 PDF。"""
    register_fonts()
    content = json.loads(CONTENT_PATH.read_text(encoding="utf-8"))
    if [chapter["number"] for chapter in content["chapters"]] != [1, 2, 3]:
        raise ValueError("阶段稿必须且仅包含第 1～3 章。")
    style_map = styles()
    OUTPUT_PATH.parent.mkdir(parents=True, exist_ok=True)
    document = ManualDocTemplate(str(OUTPUT_PATH), content["title"])
    document.multiBuild(build_story(content, style_map), maxPasses=5)
    print(OUTPUT_PATH)


if __name__ == "__main__":
    main()
