"""
Generate graduation-presentation.pptx from the Scan-To-BIM Studio draft.
Run: python plans/generate_pptx.py
Output: plans/graduation-presentation.pptx
"""

from pptx import Presentation
from pptx.util import Inches, Pt, Emu
from pptx.dml.color import RGBColor
from pptx.enum.text import PP_ALIGN
from pptx.oxml.ns import qn
from pptx.util import Inches, Pt
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import matplotlib.patches as mpatches
from matplotlib.patches import FancyArrowPatch, FancyBboxPatch
import matplotlib.gridspec as gridspec
import numpy as np
from io import BytesIO
import textwrap
from lxml import etree

# ---------------------------------------------------------------------------
# Color palette
# ---------------------------------------------------------------------------
NAVY     = RGBColor(0x1B, 0x35, 0x5E)   # dark navy header
BLUE     = RGBColor(0x14, 0x8F, 0xD0)   # accent blue
GREEN    = RGBColor(0x27, 0xAE, 0x60)   # "our system" green
ORANGE   = RGBColor(0xE6, 0x74, 0x1B)   # warning / highlight
RED_SOFT = RGBColor(0xC0, 0x39, 0x2B)
WHITE    = RGBColor(0xFF, 0xFF, 0xFF)
OFF_WHITE= RGBColor(0xF4, 0xF6, 0xF8)
DARK     = RGBColor(0x1A, 0x1A, 0x2E)
MID      = RGBColor(0x55, 0x65, 0x7A)
LIGHT_BG = RGBColor(0xF0, 0xF4, 0xF8)

# Matplotlib hex equivalents
C_NAVY   = "#1B355E"
C_BLUE   = "#148FD0"
C_GREEN  = "#27AE60"
C_ORANGE = "#E6741B"
C_RED    = "#C0392B"
C_GRAY   = "#55657A"
C_LGRAY  = "#ECF0F1"
C_GOLD   = "#F39C12"

W  = 13.33   # slide width inches
H  =  7.5    # slide height inches

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------

def rgb(r, g, b):
    return RGBColor(r, g, b)

def new_prs():
    prs = Presentation()
    prs.slide_width  = Inches(W)
    prs.slide_height = Inches(H)
    return prs

def blank_slide(prs):
    layout = prs.slide_layouts[6]   # completely blank
    return prs.slides.add_slide(layout)

def set_bg(slide, color: RGBColor):
    bg = slide.background
    fill = bg.fill
    fill.solid()
    fill.fore_color.rgb = color

def txb(slide, left, top, width, height):
    return slide.shapes.add_textbox(Inches(left), Inches(top), Inches(width), Inches(height))

def para(tf, text, size=18, bold=False, color=DARK, align=PP_ALIGN.LEFT, space_before=0, space_after=0):
    p = tf.add_paragraph()
    p.text = text
    p.alignment = align
    r = p.runs[0] if p.runs else p.add_run()
    r.font.size  = Pt(size)
    r.font.bold  = bold
    r.font.color.rgb = color
    p.space_before = Pt(space_before)
    p.space_after  = Pt(space_after)
    return p

def header_bar(slide, title, subtitle=None, bg=NAVY, title_color=WHITE, sub_color=None):
    """Navy bar across the top with white title."""
    rect = slide.shapes.add_shape(1, Inches(0), Inches(0), Inches(W), Inches(1.25))
    rect.fill.solid()
    rect.fill.fore_color.rgb = bg
    rect.line.fill.background()

    tb = txb(slide, 0.2, 0.08, W - 0.4, 1.1)
    tf = tb.text_frame
    tf.word_wrap = True
    p = tf.paragraphs[0]
    p.text = title
    p.alignment = PP_ALIGN.LEFT
    r = p.runs[0]
    r.font.size  = Pt(28)
    r.font.bold  = True
    r.font.color.rgb = title_color

    if subtitle:
        p2 = tf.add_paragraph()
        p2.text = subtitle
        p2.alignment = PP_ALIGN.LEFT
        r2 = p2.runs[0]
        r2.font.size = Pt(14)
        r2.font.color.rgb = sub_color or RGBColor(0xB0, 0xC4, 0xDE)

def fig_to_stream(fig, dpi=150):
    buf = BytesIO()
    fig.savefig(buf, format="png", dpi=dpi, bbox_inches="tight", facecolor=fig.get_facecolor())
    plt.close(fig)
    buf.seek(0)
    return buf

def add_img(slide, stream, left, top, width=None, height=None):
    if width and height:
        slide.shapes.add_picture(stream, Inches(left), Inches(top), Inches(width), Inches(height))
    elif width:
        slide.shapes.add_picture(stream, Inches(left), Inches(top), width=Inches(width))
    elif height:
        slide.shapes.add_picture(stream, Inches(left), Inches(top), height=Inches(height))
    else:
        slide.shapes.add_picture(stream, Inches(left), Inches(top))

def bullet_box(slide, left, top, width, height, items, size=16, color=DARK, bold_first=False):
    tb = txb(slide, left, top, width, height)
    tf = tb.text_frame
    tf.word_wrap = True
    first = True
    for item in items:
        if first:
            p = tf.paragraphs[0]
            first = False
        else:
            p = tf.add_paragraph()
        p.text = item
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(size)
        r.font.color.rgb = color
        r.font.bold = bold_first and (item == items[0])
        p.space_after = Pt(4)

def label_box(slide, left, top, width, height, text, size=14, color=WHITE, bg=NAVY, bold=False):
    rect = slide.shapes.add_shape(1, Inches(left), Inches(top), Inches(width), Inches(height))
    rect.fill.solid()
    rect.fill.fore_color.rgb = bg
    rect.line.fill.background()
    tf = rect.text_frame
    tf.word_wrap = True
    p = tf.paragraphs[0]
    p.text = text
    p.alignment = PP_ALIGN.CENTER
    r = p.runs[0] if p.runs else p.add_run()
    r.font.size = Pt(size)
    r.font.color.rgb = color
    r.font.bold = bold
    from pptx.util import Pt as PPt
    tf.margin_top = PPt(4)
    tf.margin_bottom = PPt(4)

# ---------------------------------------------------------------------------
# Chart generators
# ---------------------------------------------------------------------------

def chart_lifecycle_pie():
    fig, ax = plt.subplots(figsize=(5, 4), facecolor="white")
    sizes = [60, 25, 15]
    labels = ["Operations &\nMaintenance\n(O&M)", "Construction", "Design"]
    colors = [C_ORANGE, C_BLUE, C_NAVY]
    explode = (0.06, 0, 0)
    wedges, texts, autotexts = ax.pie(
        sizes, labels=labels, autopct="%1.0f%%", colors=colors,
        explode=explode, startangle=140,
        textprops={"fontsize": 11, "color": "#1A1A2E"},
        wedgeprops={"linewidth": 1.5, "edgecolor": "white"},
    )
    for at in autotexts:
        at.set_fontsize(12)
        at.set_fontweight("bold")
        at.set_color("white")
    ax.set_title("Building Lifecycle Cost Distribution", fontsize=13, fontweight="bold",
                 color=C_NAVY, pad=14)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_market_bar():
    fig, ax = plt.subplots(figsize=(6, 3.5), facecolor="white")
    years = [2022, 2024, 2026, 2028, 2029]
    vals  = [7.9, 10.2, 12.1, 14.3, 15.0]
    bars = ax.bar(years, vals, color=[C_BLUE]*4 + [C_GREEN], edgecolor="white", linewidth=1.2, width=1.2)
    ax.set_ylabel("Market Size (USD Billion)", fontsize=10, color=C_GRAY)
    ax.set_title("Global BIM Market Growth", fontsize=13, fontweight="bold", color=C_NAVY)
    ax.set_ylim(0, 17)
    ax.set_xticks(years)
    ax.set_xticklabels([str(y) for y in years], fontsize=10)
    ax.spines["top"].set_visible(False)
    ax.spines["right"].set_visible(False)
    ax.spines["left"].set_color(C_LGRAY)
    ax.spines["bottom"].set_color(C_LGRAY)
    ax.yaxis.set_tick_params(color=C_LGRAY)
    ax.set_facecolor("white")
    for bar, val in zip(bars, vals):
        ax.text(bar.get_x() + bar.get_width()/2, bar.get_height() + 0.2,
                f"${val}B", ha="center", va="bottom", fontsize=9.5, fontweight="bold", color=C_NAVY)
    # annotation arrow for 2029
    ax.annotate("Projected →", xy=(2029, 15), xytext=(2027.5, 16),
                fontsize=9, color=C_GREEN,
                arrowprops=dict(arrowstyle="->", color=C_GREEN))
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_process_flow():
    fig, ax = plt.subplots(figsize=(10, 2.6), facecolor="white")
    ax.set_xlim(0, 10)
    ax.set_ylim(0, 1)
    ax.axis("off")
    steps = ["Raw LiDAR\nScan", "Data Cleaning\n& Noise Removal", "Downsampling /\nDensity Norm.", "Semantic\nSegmentation", "BIM Model\nConversion"]
    colors = [C_BLUE, C_NAVY, C_NAVY, C_NAVY, C_GREEN]
    for i, (step, col) in enumerate(zip(steps, colors)):
        x = i * 2.0 + 0.1
        box = FancyBboxPatch((x, 0.15), 1.65, 0.65, boxstyle="round,pad=0.05",
                             facecolor=col, edgecolor="white", linewidth=1.5)
        ax.add_patch(box)
        ax.text(x + 0.825, 0.48, step, ha="center", va="center",
                fontsize=8.5, color="white", fontweight="bold", linespacing=1.3)
        if i < len(steps) - 1:
            ax.annotate("", xy=(x + 1.78, 0.48), xytext=(x + 1.65, 0.48),
                        arrowprops=dict(arrowstyle="->", color=C_GRAY, lw=1.5))
    fig.tight_layout(pad=0)
    return fig_to_stream(fig)

def chart_architecture():
    fig, ax = plt.subplots(figsize=(11, 5.2), facecolor="white")
    ax.set_xlim(0, 11)
    ax.set_ylim(0, 5.5)
    ax.axis("off")

    def box(x, y, w, h, label, sublabel=None, color=C_NAVY, fsize=9):
        b = FancyBboxPatch((x, y), w, h, boxstyle="round,pad=0.07",
                           facecolor=color, edgecolor="white", linewidth=1.5)
        ax.add_patch(b)
        if sublabel:
            ax.text(x+w/2, y+h*0.6, label, ha="center", va="center",
                    fontsize=fsize, color="white", fontweight="bold")
            ax.text(x+w/2, y+h*0.25, sublabel, ha="center", va="center",
                    fontsize=7.5, color="#B0C4DE")
        else:
            ax.text(x+w/2, y+h/2, label, ha="center", va="center",
                    fontsize=fsize, color="white", fontweight="bold", linespacing=1.3)

    def arrow(x1, y1, x2, y2):
        ax.annotate("", xy=(x2, y2), xytext=(x1, y1),
                    arrowprops=dict(arrowstyle="->", color=C_GRAY, lw=1.5))

    # Input file
    box(0.1, 4.7, 2.0, 0.65, ".xyz / .e57 File", color="#2C3E50", fsize=10)

    # C# Pipeline box
    ax.add_patch(FancyBboxPatch((0.1, 1.1), 7.2, 3.4, boxstyle="round,pad=0.1",
                                facecolor="#EBF5FB", edgecolor=C_NAVY, linewidth=2))
    ax.text(3.7, 4.35, "C# Pipeline  (.NET 10)", ha="center", fontsize=10,
            fontweight="bold", color=C_NAVY)

    stages = [
        ("1. Read + Validate",         0.3, 3.8),
        ("2. Density Reduction",        0.3, 3.3),
        ("3. Scan Quality Preflight",   0.3, 2.8),
        ("4. Normal Estimation",        0.3, 2.3),
        ("5. DBSCAN Noise Removal",     0.3, 1.8),
        ("6. Region-Growing",           3.8, 3.8),
        ("7. PCA Features",             3.8, 3.3),
        ("8A. Geometry Rules (Tier-B)", 3.8, 2.8),
        ("8B. RandLA-Net ──────────►",  3.8, 2.3),
        ("9. Fusion Policy",            3.8, 1.8),
        ("10. BIM Export",              3.8, 1.3),
    ]
    for label, x, y in stages:
        ax.text(x, y, "• " + label, fontsize=8.5, color=C_NAVY, va="center")

    # Python ML worker
    box(7.6, 2.1, 3.0, 0.75, "RandLA Worker\n(:8000 / RandLA-Net)", color=C_BLUE, fsize=8.5)

    # AI Sidecar box
    box(0.1, 0.05, 5.3, 0.9, "AI Sidecar  (Python / Ollama)  :8765", sublabel="gemma4:12b → qwen3:8b   │   Action Plan JSON", color="#1A5276", fsize=9)

    # Revit box
    box(5.7, 0.05, 5.1, 0.9, "Revit Add-In  (WPF + WebView2)", sublabel="React UI  →  ExternalEvent  →  Native Revit elements", color="#1E8449", fsize=9)

    # Arrows
    arrow(1.1, 4.7, 1.1, 4.5)       # file → pipeline
    arrow(1.1, 1.1, 1.1, 0.95)      # pipeline → sidecar
    arrow(5.4, 0.48, 5.7, 0.48)     # sidecar → revit
    arrow(7.6, 2.45, 7.42, 2.45)    # pipeline → ml worker (back arrow handled by label)

    fig.tight_layout(pad=0.2)
    return fig_to_stream(fig)

def chart_voxel_diagram():
    fig, axes = plt.subplots(1, 2, figsize=(7, 3.2), facecolor="white")
    rng = np.random.default_rng(42)
    for ax, (n, title, col) in zip(axes, [(2000, "Raw Scan\n(~2000 pts, non-uniform)", C_BLUE),
                                           (320,  "After Voxel Grid\n(~320 pts, uniform 2cm)", C_GREEN)]):
        pts = rng.uniform(0, 1, (n, 2))
        ax.scatter(pts[:, 0], pts[:, 1], s=2.5 if n > 500 else 8, c=col, alpha=0.6)
        ax.set_title(title, fontsize=9.5, fontweight="bold", color=C_NAVY)
        ax.set_xticks([]); ax.set_yticks([])
        for spine in ax.spines.values():
            spine.set_edgecolor(C_LGRAY)
        ax.set_facecolor("#F8FBFF")
    fig.tight_layout(pad=1.0)
    return fig_to_stream(fig)

def chart_region_growing():
    fig, ax = plt.subplots(figsize=(6, 3.5), facecolor="white")
    rng = np.random.default_rng(7)
    colors_seg = [C_BLUE, C_GREEN, C_ORANGE, C_NAVY, "#9B59B6"]
    labels_seg = ["Wall A", "Wall B", "Floor", "Ceiling", "Clutter"]
    for i, (col, lbl) in enumerate(zip(colors_seg, labels_seg)):
        if lbl == "Floor":
            pts = rng.uniform(0, 1, (180, 2)) * [5.5, 0.4] + [0, -0.1]
        elif lbl == "Ceiling":
            pts = rng.uniform(0, 1, (130, 2)) * [5.5, 0.4] + [0, 3.8]
        elif lbl == "Wall A":
            pts = rng.uniform(0, 1, (120, 2)) * [0.4, 3.5] + [-0.1, 0.3]
        elif lbl == "Wall B":
            pts = rng.uniform(0, 1, (120, 2)) * [0.4, 3.5] + [5.0, 0.3]
        else:
            pts = rng.uniform(1.5, 3.5, (40, 2))
        ax.scatter(pts[:, 0], pts[:, 1], s=6, c=col, label=lbl, alpha=0.75)
    ax.set_title("Region-Growing Output — One Colour = One Segment", fontsize=10, fontweight="bold", color=C_NAVY)
    ax.legend(fontsize=8.5, loc="upper right", framealpha=0.9)
    ax.set_xticks([]); ax.set_yticks([])
    ax.set_facecolor("#F8FBFF")
    for sp in ax.spines.values():
        sp.set_edgecolor(C_LGRAY)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_fusion_policy():
    fig, ax = plt.subplots(figsize=(9, 4.8), facecolor="white")
    ax.set_xlim(0, 9); ax.set_ylim(0, 5); ax.axis("off")

    def node(x, y, w, h, text, color=C_NAVY, fsize=8.5, tcolor="white"):
        b = FancyBboxPatch((x-w/2, y-h/2), w, h, boxstyle="round,pad=0.07",
                           facecolor=color, edgecolor="white", linewidth=1.2)
        ax.add_patch(b)
        ax.text(x, y, text, ha="center", va="center", fontsize=fsize,
                color=tcolor, fontweight="bold", linespacing=1.3)

    def arr(x1, y1, x2, y2, lbl="", color=C_GRAY):
        ax.annotate("", xy=(x2, y2), xytext=(x1, y1),
                    arrowprops=dict(arrowstyle="->", color=color, lw=1.3))
        if lbl:
            mx, my = (x1+x2)/2, (y1+y2)/2
            ax.text(mx+0.05, my, lbl, fontsize=7.5, color=color)

    node(4.5, 4.6, 5.2, 0.55, "SEGMENT with Geometry Label + RandLA Vote", color="#2C3E50", fsize=9)
    node(4.5, 3.7, 4.5, 0.55, "Model confident? (cov≥50%, vote≥65%, conf≥60%)", color=C_BLUE, fsize=8.5)
    arr(4.5, 4.32, 4.5, 3.97)
    node(1.8, 2.5, 2.8, 0.55, "Priority class?\n(wall/floor/door…)", color=C_NAVY, fsize=8)
    node(7.5, 2.5, 2.4, 0.55, "Geometry plausible?\n(shape rules check)", color=C_NAVY, fsize=8)
    arr(3.1, 3.7, 2.3, 2.78, "YES")
    arr(6.0, 3.7, 7.1, 2.78, "NO →")
    node(1.8, 1.45, 2.6, 0.55, "USE MODEL LABEL", color=C_GREEN, fsize=9)
    node(7.5, 1.45, 2.4, 0.55, "USE GEOMETRY\nLABEL", color=C_ORANGE, fsize=8.5)
    node(4.5, 1.45, 2.3, 0.55, "ReviewRequired", color=C_RED, fsize=9)
    arr(1.8, 2.22, 1.8, 1.73, "YES")
    ax.text(0.85, 2.15, "NO→ ReviewRequired", fontsize=7.5, color=C_RED)
    arr(7.5, 2.22, 7.5, 1.73, "YES")
    ax.text(7.55, 2.13, "NO→", fontsize=7.5, color=C_GRAY)
    arr(4.5, 3.42, 4.5, 1.73, "model fails →", color=C_RED)

    fig.tight_layout(pad=0.3)
    return fig_to_stream(fig)

def chart_processing_time():
    fig, ax = plt.subplots(figsize=(7, 3.0), facecolor="white")
    stages = ["Preprocessing +\nSegmentation", "RandLA-Net\n(GPU)", "LLM Planning\n(Ollama)", "Revit Draw"]
    lo = [1, 30, 20, 1]
    hi = [10, 180, 60, 4]
    y = np.arange(len(stages))
    bars = ax.barh(y, hi, height=0.45, color=[C_BLUE, C_ORANGE, C_NAVY, C_GREEN], alpha=0.85)
    ax.barh(y, lo, height=0.45, color="white", alpha=1.0)
    ax.set_yticks(y)
    ax.set_yticklabels(stages, fontsize=9.5)
    ax.set_xlabel("Seconds", fontsize=9.5, color=C_GRAY)
    ax.set_title("Processing Time per Stage (single room — estimates, not benchmarked)",
                 fontsize=10, fontweight="bold", color=C_NAVY)
    for bar, l, h in zip(bars, lo, hi):
        ax.text(h + 2, bar.get_y() + bar.get_height()/2,
                f"{l}–{h}s", va="center", fontsize=8.5, color=C_NAVY)
    ax.spines["top"].set_visible(False)
    ax.spines["right"].set_visible(False)
    ax.set_xlim(0, 220)
    ax.set_facecolor("white")
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_vote_aggregation():
    fig, axes = plt.subplots(1, 2, figsize=(7.5, 3.0), facecolor="white")
    # Left: vote histogram for one segment
    ax = axes[0]
    labels = ["Wall", "Floor", "Ceiling", "Clutter", "Door"]
    votes  = [74, 8, 6, 9, 3]
    cols   = [C_GREEN if v == max(votes) else C_LGRAY for v in votes]
    ax.bar(labels, votes, color=cols, edgecolor="white", linewidth=1)
    ax.set_title("Vote Histogram — Segment 042", fontsize=9.5, fontweight="bold", color=C_NAVY)
    ax.set_ylabel("Point Votes", fontsize=8.5, color=C_GRAY)
    ax.spines["top"].set_visible(False)
    ax.spines["right"].set_visible(False)
    ax.set_facecolor("white")
    ax.annotate("74%\nvote ratio\n✓ ACCEPTED", xy=("Wall", 74), xytext=("Ceiling", 68),
                fontsize=8, color=C_GREEN, fontweight="bold",
                arrowprops=dict(arrowstyle="->", color=C_GREEN))
    # Right: thresholds table
    ax2 = axes[1]
    ax2.axis("off")
    data = [["Metric", "Required", "Segment 042"],
            ["Coverage ratio", "≥ 50%", "91%  ✓"],
            ["Winning vote ratio", "≥ 65%", "74%  ✓"],
            ["Mean confidence", "≥ 0.60", "0.79  ✓"]]
    tbl = ax2.table(cellText=data[1:], colLabels=data[0],
                    cellLoc="center", loc="center",
                    colWidths=[0.45, 0.28, 0.28])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(9)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold")
        elif "✓" in str(cell.get_text().get_text()):
            cell.set_facecolor("#EAFAF1")
        cell.set_edgecolor("#E0E0E0")
    ax2.set_title("Acceptance Thresholds", fontsize=9.5, fontweight="bold", color=C_NAVY)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_three_views():
    fig, axes = plt.subplots(1, 3, figsize=(9, 3.5), facecolor="white")
    rng = np.random.default_rng(1)
    titles = ["View 1: Raw", "View 2: Segmented", "View 3: Classified (Semantic)"]
    for idx, (ax, title) in enumerate(zip(axes, titles)):
        n_wall_l = 200; n_wall_r = 180; n_floor = 300; n_ceil = 220; n_clutter = 40
        pts_wl = rng.uniform(0,1,(n_wall_l,2))*[0.2,3]+[0,0.2]
        pts_wr = rng.uniform(0,1,(n_wall_r,2))*[0.2,3]+[2.8,0.2]
        pts_fl = rng.uniform(0,1,(n_floor,2))*[3,0.3]+[0,0]
        pts_cl = rng.uniform(0,1,(n_ceil,2))*[3,0.3]+[0,3.2]
        pts_cl2= rng.uniform(0.5,2.5,(n_clutter,2))

        if idx == 0:
            intensity = rng.uniform(0.3, 1.0, n_wall_l+n_wall_r+n_floor+n_ceil+n_clutter)
            all_pts = np.vstack([pts_wl, pts_wr, pts_fl, pts_cl, pts_cl2])
            ax.scatter(all_pts[:,0], all_pts[:,1], s=3, c=intensity, cmap="viridis", alpha=0.7)
        elif idx == 1:
            seg_colors = ([C_BLUE]*n_wall_l + [C_NAVY]*n_wall_r +
                          [C_ORANGE]*n_floor + ["#8E44AD"]*n_ceil + [C_GRAY]*n_clutter)
            all_pts = np.vstack([pts_wl, pts_wr, pts_fl, pts_cl, pts_cl2])
            ax.scatter(all_pts[:,0], all_pts[:,1], s=3, c=seg_colors, alpha=0.7)
        else:
            sem_cols = (["#3498DB"]*n_wall_l + ["#3498DB"]*n_wall_r +
                        ["#27AE60"]*n_floor + ["#E67E22"]*n_ceil + ["#E74C3C"]*n_clutter)
            all_pts = np.vstack([pts_wl, pts_wr, pts_fl, pts_cl, pts_cl2])
            ax.scatter(all_pts[:,0], all_pts[:,1], s=3, c=sem_cols, alpha=0.7)
            handles = [mpatches.Patch(color="#3498DB", label="Wall"),
                       mpatches.Patch(color="#27AE60", label="Floor"),
                       mpatches.Patch(color="#E67E22", label="Ceiling"),
                       mpatches.Patch(color="#E74C3C", label="Clutter")]
            ax.legend(handles=handles, fontsize=7, loc="upper right", framealpha=0.9)
        ax.set_title(title, fontsize=9, fontweight="bold", color=C_NAVY)
        ax.set_xticks([]); ax.set_yticks([])
        ax.set_facecolor("#F8FBFF")
        for sp in ax.spines.values():
            sp.set_edgecolor(C_LGRAY)
    fig.suptitle("Same Room Scan — Three Progressive Interpretations", fontsize=10,
                 fontweight="bold", color=C_NAVY, y=1.02)
    fig.tight_layout(pad=0.8)
    return fig_to_stream(fig)

def chart_ollama_flow():
    fig, ax = plt.subplots(figsize=(8, 2.4), facecolor="white")
    ax.set_xlim(0, 8); ax.set_ylim(0, 1); ax.axis("off")
    nodes = [
        (0.7, "AI Sidecar\n(Python)", C_NAVY),
        (2.8, "Ollama\n(:11434)", C_BLUE),
        (4.9, "Gemma4\n12B-QAT", "#8E44AD"),
        (7.0, "Action Plan\nJSON", C_GREEN),
    ]
    for x, lbl, col in nodes:
        b = FancyBboxPatch((x-0.7, 0.15), 1.4, 0.65, boxstyle="round,pad=0.07",
                           facecolor=col, edgecolor="white", linewidth=1.5)
        ax.add_patch(b)
        ax.text(x, 0.48, lbl, ha="center", va="center", fontsize=9, color="white",
                fontweight="bold", linespacing=1.3)
    arrows = [(1.4, 2.1), (3.5, 4.2), (5.6, 6.3)]
    for x1, x2 in arrows:
        ax.annotate("", xy=(x2-0.7+0.05, 0.48), xytext=(x1+0.05, 0.48),
                    arrowprops=dict(arrowstyle="->", color=C_GRAY, lw=1.5))
    ax.text(4.0, 0.05, "No data leaves the machine — fully local inference", ha="center",
            fontsize=8.5, color=C_GRAY, style="italic")
    fig.tight_layout(pad=0.2)
    return fig_to_stream(fig)

def chart_competitor_table():
    fig, ax = plt.subplots(figsize=(11, 4.5), facecolor="white")
    ax.axis("off")
    cols = ["Feature", "ReCap / CloudWorx", "Aurivus", "BIMStruct3D\n(2026)", "Our System"]
    rows = [
        ["Automation",         "Manual modelling", "Automated cloud", "Automated pipeline", "Automated + LLM"],
        ["Classification",     "None / manual",    "Proprietary (black box)", "Deep learning", "Rules + RandLA Fusion"],
        ["LLM Integration",    "None",             "None",             "None",              "Planning + Q&A + Constraints"],
        ["Native Revit",       "Plugin overlay",   "Export only",      "Not Revit-native",  "Native ExternalEvent"],
        ["Local / Offline",    "Cloud only",       "Cloud only",       "Research proto",    "Fully local — Ollama"],
        ["User Control",       "Limited",          "Minimal",          "Research only",     "Full review gate + Draw"],
    ]
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="center", loc="center",
                   colWidths=[0.22, 0.18, 0.16, 0.18, 0.20])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(9)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold", fontsize=9.5)
            cell.set_height(0.14)
        elif c == 4:  # Our system column
            cell.set_facecolor("#E8F8F0")
            cell.set_text_props(color=C_NAVY, fontweight="bold")
        elif r % 2 == 0:
            cell.set_facecolor("#F5F8FF")
        cell.set_edgecolor("#D0D8E4")
        if r > 0:
            cell.set_height(0.115)
    # Bold "Our System" header
    tbl[0, 4].set_facecolor(C_GREEN)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_research_positioning():
    fig, ax = plt.subplots(figsize=(10, 4.2), facecolor="white")
    ax.axis("off")
    cols = ["Capability", "Industry Average", "Our System"]
    rows = [
        ["Automation",              "Semi-automatic (manual modelling)", "Fully automated + LLM review"],
        ["Geometric rules",         "Basic planarity checks",            "Multi-feature cascaded rules"],
        ["Deep learning",           "Either/or approach",                "Fused with geometry (both)"],
        ["LLM integration",         "None",                              "Action planning + Q&A + constraints"],
        ["Revit integration",       "Plugin-level (overlay)",            "Native element creation"],
        ["Local / offline",         "Cloud-dependent",                   "Fully local — Ollama"],
        ["SaaS potential",          "Limited",                           "WebView2 / browser-native"],
    ]
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="center", loc="center",
                   colWidths=[0.30, 0.35, 0.35])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(9.5)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold", fontsize=10)
            cell.set_height(0.13)
        elif c == 2:
            cell.set_facecolor("#E8F8F0")
            cell.set_text_props(color=C_NAVY, fontweight="bold")
        elif r % 2 == 0:
            cell.set_facecolor("#F5F8FF")
        cell.set_edgecolor("#D0D8E4")
        if r > 0:
            cell.set_height(0.105)
    tbl[0, 2].set_facecolor(C_GREEN)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_tech_stack():
    fig, ax = plt.subplots(figsize=(11, 5.0), facecolor="white")
    ax.axis("off")
    cols = ["Layer", "Technology", "Purpose"]
    rows = [
        ["Pipeline",       "C# / .NET 10",                   "Geometry processing, KD-tree, region growing, PCA, fusion"],
        ["API",            "ASP.NET Core (.NET 10)",          "Async job queue, artifact serving, REST endpoints"],
        ["ML Worker",      "Python 3 / PyTorch",              "RandLA-Net inference on :8765"],
        ["AI Sidecar",     "Python 3 / FastAPI",              "Ollama bridge, action planning, chat, constraints"],
        ["LLM Hosting",    "Ollama",                          "Local model inference — no cloud, no API keys"],
        ["Primary LLM",    "Gemma 4 12B-it-QAT",             "Action planning, element review"],
        ["Fallback LLM",   "Qwen3 8B",                       "Auto-selected when VRAM < 10GB"],
        ["Deep Learning",  "RandLA-Net (PyTorch)",            "Point cloud segmentation, S3DIS-13"],
        ["Studio UI",      "React 19 / TypeScript / Vite",   "Browser-based review interface"],
        ["3D Viewer",      "Three.js",                        "Real-time WebGL point cloud rendering"],
        ["Revit Add-In",   "C# / .NET 4.8 / WPF",            "Revit API, ExternalEvent transaction"],
        ["Browser Host",   "WebView2",                        "Embeds React UI inside Revit WPF window"],
    ]
    layer_colors = {
        "Pipeline": "#D6EAF8", "API": "#D6EAF8",
        "ML Worker": "#FDEBD0", "AI Sidecar": "#FDEBD0",
        "LLM Hosting": "#E8DAEF", "Primary LLM": "#E8DAEF", "Fallback LLM": "#E8DAEF",
        "Deep Learning": "#FDEBD0",
        "Studio UI": "#D5F5E3", "3D Viewer": "#D5F5E3",
        "Revit Add-In": "#FADBD8", "Browser Host": "#FADBD8",
    }
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="left", loc="center",
                   colWidths=[0.17, 0.25, 0.55])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(9)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold", fontsize=10)
            cell.set_height(0.10)
        else:
            layer = rows[r-1][0]
            if c == 0:
                cell.set_facecolor(layer_colors.get(layer, "white"))
                cell.set_text_props(fontweight="bold", color=C_NAVY)
            cell.set_edgecolor("#D0D8E4")
            cell.set_height(0.075)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_randla_pipeline():
    fig, ax = plt.subplots(figsize=(9, 2.5), facecolor="white")
    ax.set_xlim(0, 9); ax.set_ylim(0, 1); ax.axis("off")
    steps = [
        ("Scene Bundle\n(.xyz + .json)", C_NAVY),
        ("HTTP POST\n:8765", C_GRAY),
        ("RandLA-Net\nInference", "#8E44AD"),
        ("Per-point\nlabel + conf.", C_BLUE),
        ("Vote\nAggregation", C_GREEN),
        ("Segment\nLabel", C_GREEN),
    ]
    for i, (lbl, col) in enumerate(steps):
        x = i * 1.55 + 0.1
        b = FancyBboxPatch((x, 0.15), 1.25, 0.65, boxstyle="round,pad=0.06",
                           facecolor=col, edgecolor="white", linewidth=1.5)
        ax.add_patch(b)
        ax.text(x + 0.625, 0.48, lbl, ha="center", va="center",
                fontsize=8, color="white", fontweight="bold", linespacing=1.3)
        if i < len(steps) - 1:
            ax.annotate("", xy=(x + 1.35, 0.48), xytext=(x + 1.25, 0.48),
                        arrowprops=dict(arrowstyle="->", color=C_GRAY, lw=1.5))
    fig.tight_layout(pad=0)
    return fig_to_stream(fig)

def chart_hardware_table():
    fig, ax = plt.subplots(figsize=(9, 2.8), facecolor="white")
    ax.axis("off")
    cols = ["Scanner Class", "Examples", "Accuracy", "Output"]
    rows = [
        ["Professional terrestrial", "Leica BLK360, FARO Focus, Trimble X7", "< 2mm at 10m", ".e57"],
        ["Mid-range handheld",        "NavVis M6, FARO Freestyle",             "~5mm",         ".e57"],
        ["Consumer LiDAR",            "iPhone 14 Pro+, iPad Pro + Polycam",    "~10–30mm",     ".e57 / .xyz"],
    ]
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="center", loc="center",
                   colWidths=[0.25, 0.40, 0.18, 0.17])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(10)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold")
            cell.set_height(0.20)
        elif r == 3:
            cell.set_facecolor("#E8F8F0")
            cell.set_text_props(color=C_NAVY)
        elif r % 2 == 0:
            cell.set_facecolor("#F5F8FF")
        cell.set_edgecolor("#D0D8E4")
        if r > 0:
            cell.set_height(0.18)
    ax.set_title("LiDAR Hardware Range", fontsize=11, fontweight="bold", color=C_NAVY, pad=10)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_sidecar_flow():
    fig, ax = plt.subplots(figsize=(9, 2.8), facecolor="white")
    ax.set_xlim(0, 9); ax.set_ylim(0, 1.2); ax.axis("off")
    steps = [
        ("ai_revit_\nreview.json\n(compact)", C_NAVY),
        ("LLM\nInput\n(no coords)", C_BLUE),
        ("Ollama\nDecision", "#8E44AD"),
        ("Rehydrate\nGeometry", C_ORANGE),
        ("ai_revit_\naction_plan\n.json", C_GREEN),
    ]
    for i, (lbl, col) in enumerate(steps):
        x = i * 1.85 + 0.1
        b = FancyBboxPatch((x, 0.2), 1.55, 0.8, boxstyle="round,pad=0.07",
                           facecolor=col, edgecolor="white", linewidth=1.5)
        ax.add_patch(b)
        ax.text(x + 0.775, 0.60, lbl, ha="center", va="center",
                fontsize=8, color="white", fontweight="bold", linespacing=1.3)
        if i < len(steps) - 1:
            ax.annotate("", xy=(x + 1.67, 0.60), xytext=(x + 1.55, 0.60),
                        arrowprops=dict(arrowstyle="->", color=C_GRAY, lw=1.8))
    ax.text(4.5, 0.05, "Coordinates never enter the LLM — rehydrated deterministically after decision",
            ha="center", fontsize=8.5, color=C_GRAY, style="italic")
    fig.tight_layout(pad=0)
    return fig_to_stream(fig)

def chart_port_map():
    fig, ax = plt.subplots(figsize=(6.0, 2.6), facecolor="white")
    ax.axis("off")
    cols = ["Service", "Port", "Role"]
    rows = [
        ["Pipeline API (ASP.NET)", ":5055", "Upload, jobs, artifacts, review"],
        ["RandLA worker (Python)", ":8000", "POST /predict_randla (default)"],
        ["AI sidecar (FastAPI)", ":8765", "/ai/chat, /ai/plan (Ollama bridge)"],
        ["Ollama (LLM host)", ":11434", "Serves gemma4 / qwen3 locally"],
    ]
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="left", loc="center",
                   colWidths=[0.34, 0.14, 0.52])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(9.5)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold")
            cell.set_height(0.18)
        else:
            if c == 1:
                cell.set_text_props(fontweight="bold", color=C_BLUE)
            if r % 2 == 0:
                cell.set_facecolor("#F5F8FF")
            cell.set_height(0.16)
        cell.set_edgecolor("#D0D8E4")
    ax.set_title("Local Service Port Map", fontsize=11, fontweight="bold", color=C_NAVY, pad=8)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_api_flow():
    fig, ax = plt.subplots(figsize=(7.2, 5.0), facecolor="white")
    ax.set_xlim(0, 7.2); ax.set_ylim(0, 5.2); ax.axis("off")

    def box(x, y, w, h, label, color=C_NAVY, fs=9, tcolor="white"):
        b = FancyBboxPatch((x, y), w, h, boxstyle="round,pad=0.06",
                           facecolor=color, edgecolor="white", linewidth=1.4)
        ax.add_patch(b)
        ax.text(x + w / 2, y + h / 2, label, ha="center", va="center",
                fontsize=fs, color=tcolor, fontweight="bold", linespacing=1.2)

    def varrow(x, y1, y2, lbl=""):
        ax.annotate("", xy=(x, y2), xytext=(x, y1),
                    arrowprops=dict(arrowstyle="->", color=C_GRAY, lw=1.6))
        if lbl:
            ax.text(x + 0.12, (y1 + y2) / 2, lbl, fontsize=7.8, color=C_GRAY, va="center")

    cx = 1.9
    box(0.5, 4.45, 2.8, 0.6, "React UI (browser / WebView2)", color="#2C3E50", fs=9)
    varrow(cx, 4.45, 4.05, "POST /v1/jobs/upload")
    box(0.5, 3.45, 2.8, 0.6, "Pipeline API  (:5055)", color=C_NAVY, fs=9)
    varrow(cx, 3.45, 3.05, "enqueue")
    box(0.5, 2.45, 2.8, 0.6, "Queue → JobProcessor", color=C_NAVY, fs=9)
    varrow(cx, 2.45, 2.05, "writes artifacts")
    box(0.5, 1.45, 2.8, 0.6, ".tmp/<Area>/<Room>/", color="#1A5276", fs=8.5)

    # Worker branch
    box(4.0, 2.35, 3.0, 0.8, "RandLA worker (:8000)\nAI sidecar (:8765)", color=C_BLUE, fs=8.5)
    ax.annotate("", xy=(4.0, 2.75), xytext=(3.3, 2.75),
                arrowprops=dict(arrowstyle="<->", color=C_GRAY, lw=1.4))

    # Poll endpoints box
    box(4.0, 0.2, 3.0, 1.7, "", color="#EBF5FB", tcolor=C_NAVY)
    poll = ("React UI polls:\n"
            "GET /v1/jobs/{id}\n"
            "GET …/artifacts\n"
            "GET …/review-queue\n"
            "POST …/review/confirm")
    ax.text(5.5, 1.05, poll, ha="center", va="center", fontsize=8, color=C_NAVY, linespacing=1.5)
    ax.annotate("", xy=(5.5, 1.9), xytext=(5.5, 2.35),
                arrowprops=dict(arrowstyle="->", color=C_GRAY, lw=1.4))

    fig.tight_layout(pad=0.2)
    return fig_to_stream(fig)

def chart_eval_criteria():
    fig, ax = plt.subplots(figsize=(6.4, 3.0), facecolor="white")
    ax.axis("off")
    cols = ["ID", "Criterion", "Target"]
    rows = [
        ["SC-001", "Human review queue / typical room", "≤ 7 items"],
        ["SC-002", "LLM plan valid up to 40 candidates", "0 truncations"],
        ["SC-003", "Every candidate gets a decision", "0% omission"],
        ["SC-004", "Sub-minimum dims → review/ignore", "≥ 90%"],
        ["SC-005", "Strong-candidate bypass unaffected", "100%"],
    ]
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="left", loc="center",
                   colWidths=[0.16, 0.58, 0.26])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(9.5)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold")
            cell.set_height(0.16)
        else:
            if c == 0:
                cell.set_text_props(fontweight="bold", color=C_BLUE)
            elif c == 2:
                cell.set_text_props(fontweight="bold", color=C_GREEN)
            if r % 2 == 0:
                cell.set_facecolor("#F5F8FF")
            cell.set_height(0.15)
        cell.set_edgecolor("#D0D8E4")
    ax.set_title("Feature 016 Success Criteria (design targets)", fontsize=10.5,
                 fontweight="bold", color=C_NAVY, pad=8)
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_expected_outputs():
    fig, ax = plt.subplots(figsize=(11, 4.3), facecolor="white")
    ax.axis("off")
    cols = ["Output", "What it proves"]
    rows = [
        ["*_reduced.xyz, *_filtered.xyz", "Preprocessing succeeded; density normalised"],
        ["*_segmented.xyz", "Geometry decomposed into surface patches"],
        ["*_segment_classifications.csv", "Per-segment label + confidence + evidence (audit trail)"],
        ["*_semantic_labels.xyz", "Point cloud coloured by final class (visual check)"],
        ["*_ai_revit_review.json", "Compact handoff (scalars + geometry_for_revit)"],
        ["*_ai_revit_action_plan.json", "LLM decisions + reasons + confidence (auditable)"],
        ["revit_execution_result.json", "Per-element draw success/failure by Revit ID"],
        ["Native Revit elements", "Walls, floors, ceilings, doors, windows, columns, beams"],
    ]
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="left", loc="center",
                   colWidths=[0.40, 0.60])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(10)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold")
            cell.set_height(0.11)
        else:
            if c == 0:
                cell.set_text_props(fontweight="bold", color=C_NAVY)
            if r == 8:
                cell.set_facecolor("#E8F8F0")
            elif r % 2 == 0:
                cell.set_facecolor("#F5F8FF")
            cell.set_height(0.095)
        cell.set_edgecolor("#D0D8E4")
    fig.tight_layout()
    return fig_to_stream(fig)

def chart_timeline():
    fig, ax = plt.subplots(figsize=(11, 3.6), facecolor="white")
    ax.axis("off")
    cols = ["Phase", "Focus", "Duration"]
    rows = [
        ["1. Research", "Scan-to-BIM survey, dataset (S3DIS), tooling", "TODO"],
        ["2. Geometric pipeline", "Read, downsample, normals, region growing, PCA, rules", "TODO"],
        ["3. Learned classification", "RandLA-Net, vote aggregation, fusion policy", "TODO"],
        ["4. LLM & Revit", "Sidecar, planning, WebView2/ExternalEvent, review UI", "TODO"],
        ["5. Testing & validation", "Unit/integration tests, ground-truth evaluation", "TODO"],
        ["6. Docs & presentation", "Architecture doc, this deck, demo recording", "TODO"],
    ]
    tbl = ax.table(cellText=rows, colLabels=cols, cellLoc="left", loc="center",
                   colWidths=[0.24, 0.56, 0.20])
    tbl.auto_set_font_size(False)
    tbl.set_fontsize(10)
    for (r, c), cell in tbl.get_celld().items():
        if r == 0:
            cell.set_facecolor(C_NAVY)
            cell.set_text_props(color="white", fontweight="bold")
            cell.set_height(0.14)
        else:
            if c == 0:
                cell.set_text_props(fontweight="bold", color=C_NAVY)
            elif c == 2:
                cell.set_text_props(fontweight="bold", color=C_ORANGE)
            if r % 2 == 0:
                cell.set_facecolor("#F5F8FF")
            cell.set_height(0.12)
        cell.set_edgecolor("#D0D8E4")
    ax.set_title("Project Timeline — TODO: fill from your records", fontsize=11,
                 fontweight="bold", color=C_NAVY, pad=8)
    fig.tight_layout()
    return fig_to_stream(fig)

def placeholder_img(kind, desc):
    """A dashed 'insert a visual here' box rendered as an image, with instructions for Manus."""
    fig, ax = plt.subplots(figsize=(5.0, 5.0), facecolor="white")
    ax.set_xlim(0, 10); ax.set_ylim(0, 10); ax.axis("off")
    rect = FancyBboxPatch((0.25, 0.25), 9.5, 9.5, boxstyle="round,pad=0.02",
                          facecolor="#EEF4FB", edgecolor=C_BLUE, linewidth=2.4,
                          linestyle=(0, (6, 4)))
    ax.add_patch(rect)
    ax.text(5, 8.55, "VISUAL PLACEHOLDER", ha="center", va="center",
            fontsize=15, fontweight="bold", color=C_BLUE)
    ax.text(5, 7.55, f"[ {kind} ]", ha="center", va="center",
            fontsize=12.5, fontweight="bold", color=C_NAVY)
    ax.plot([1.6, 8.4], [7.0, 7.0], color="#C5D6E8", linewidth=1)
    wrapped = textwrap.fill(desc, 36)
    ax.text(5, 4.7, wrapped, ha="center", va="center", fontsize=12,
            color="#2A2A2A", linespacing=1.55)
    ax.text(5, 0.95, "Manus: design & insert this visual here",
            ha="center", va="center", fontsize=9.5, style="italic", color=C_GRAY)
    return fig_to_stream(fig)

# ---------------------------------------------------------------------------
# Build slides
# ---------------------------------------------------------------------------

def build(prs):
    W = 13.33; H = 7.5
    slides_data = []

    def s():
        sl = blank_slide(prs)
        set_bg(sl, OFF_WHITE)
        return sl

    def section_divider(title, subtitle=""):
        sl = blank_slide(prs)
        set_bg(sl, NAVY)
        tb = txb(sl, 1.0, 2.5, W-2, 2.0)
        tf = tb.text_frame
        tf.word_wrap = True
        p = tf.paragraphs[0]
        p.text = title
        p.alignment = PP_ALIGN.CENTER
        r = p.runs[0]
        r.font.size = Pt(40)
        r.font.bold = True
        r.font.color.rgb = WHITE
        if subtitle:
            p2 = tf.add_paragraph()
            p2.text = subtitle
            p2.alignment = PP_ALIGN.CENTER
            r2 = p2.runs[0]
            r2.font.size = Pt(18)
            r2.font.color.rgb = RGBColor(0xB0, 0xC4, 0xDE)

    def content_slide(title, body_lines, image_stream=None, img_left=None, img_top=None,
                       img_w=None, img_h=None, two_col_break=None, subtitle=None,
                       placeholder=None, text_size=None):
        sl = s()
        header_bar(sl, title, subtitle)
        # A placeholder (kind, desc) becomes a right-column dashed box + speaker note.
        if placeholder is not None and image_stream is None:
            image_stream = placeholder_img(placeholder[0], placeholder[1])
            if two_col_break is None:
                two_col_break = 7.55
            if text_size is None:
                text_size = 12.5
            try:
                notes = sl.notes_slide.notes_text_frame
                notes.text = f"VISUAL TO ADD [{placeholder[0]}]: {placeholder[1]}"
            except Exception:
                pass
        base = text_size or 13.5
        if image_stream:
            if two_col_break:
                # Text on left, image on right
                text_lines = body_lines
                tb2 = txb(sl, 0.25, 1.35, two_col_break - 0.35, H - 1.5)
                tf2 = tb2.text_frame
                tf2.word_wrap = True
                first = True
                for line in text_lines:
                    if first:
                        p = tf2.paragraphs[0]; first = False
                    else:
                        p = tf2.add_paragraph()
                    bold = line.startswith("**") or line.startswith("###")
                    text = line.strip("*# ")
                    p.text = text
                    r = p.runs[0] if p.runs else p.add_run()
                    r.font.size = Pt(base if not bold else base + 1)
                    r.font.bold = bold
                    r.font.color.rgb = DARK if not bold else NAVY
                    p.space_after = Pt(3)
                add_img(sl, image_stream,
                        img_left or two_col_break, img_top or 1.5,
                        width=img_w or (W - two_col_break - 0.35))
            else:
                tb2 = txb(sl, 0.25, 1.35, W - 0.5, H * 0.45)
                tf2 = tb2.text_frame; tf2.word_wrap = True
                first = True
                for line in body_lines:
                    if first:
                        p = tf2.paragraphs[0]; first = False
                    else:
                        p = tf2.add_paragraph()
                    bold = line.startswith("**") or line.startswith("###")
                    p.text = line.strip("*# ")
                    r = p.runs[0] if p.runs else p.add_run()
                    r.font.size = Pt(13)
                    r.font.bold = bold
                    r.font.color.rgb = DARK if not bold else NAVY
                    p.space_after = Pt(3)
                add_img(sl, image_stream,
                        img_left or 0.3, img_top or (H * 0.48),
                        width=img_w or (W - 0.6), height=img_h)
        else:
            tb2 = txb(sl, 0.25, 1.35, W - 0.5, H - 1.55)
            tf2 = tb2.text_frame; tf2.word_wrap = True
            first = True
            for line in body_lines:
                if first:
                    p = tf2.paragraphs[0]; first = False
                else:
                    p = tf2.add_paragraph()
                bold = line.startswith("**") or line.startswith("###")
                p.text = line.strip("*# ")
                r = p.runs[0] if p.runs else p.add_run()
                r.font.size = Pt(14 if not bold else 15)
                r.font.bold = bold
                r.font.color.rgb = DARK if not bold else NAVY
                p.space_after = Pt(4)
        return sl

    def code_slide(title, code_lines, subtitle=None, notes=None):
        sl = s()
        header_bar(sl, title, subtitle)
        # Code box
        rect = sl.shapes.add_shape(1, Inches(0.25), Inches(1.38), Inches(W-0.5), Inches(H-1.6))
        rect.fill.solid()
        rect.fill.fore_color.rgb = RGBColor(0x1E, 0x1E, 0x2E)
        rect.line.fill.background()
        tb2 = txb(sl, 0.35, 1.45, W-0.7, H-1.75)
        tf2 = tb2.text_frame; tf2.word_wrap = True
        first = True
        for line in code_lines:
            if first:
                p = tf2.paragraphs[0]; first = False
            else:
                p = tf2.add_paragraph()
            p.text = line
            r = p.runs[0] if p.runs else p.add_run()
            r.font.size = Pt(12)
            r.font.color.rgb = RGBColor(0xA8, 0xE0, 0xFF)
            r.font.name = "Courier New"
        return sl

    # ===== TITLE SLIDE =====
    sl = blank_slide(prs)
    set_bg(sl, NAVY)
    # Decorative bar at bottom
    rect = sl.shapes.add_shape(1, Inches(0), Inches(6.8), Inches(W), Inches(0.7))
    rect.fill.solid(); rect.fill.fore_color.rgb = BLUE; rect.line.fill.background()
    # Accent line
    rect2 = sl.shapes.add_shape(1, Inches(0), Inches(6.65), Inches(W), Inches(0.1))
    rect2.fill.solid(); rect2.fill.fore_color.rgb = GREEN; rect2.line.fill.background()
    tb = txb(sl, 0.8, 1.5, 7.1, 5.0)
    tf = tb.text_frame; tf.word_wrap = True
    p = tf.paragraphs[0]
    p.text = "Scan-To-BIM Studio"
    p.alignment = PP_ALIGN.LEFT
    r = p.runs[0]; r.font.size = Pt(52); r.font.bold = True; r.font.color.rgb = WHITE
    p2 = tf.add_paragraph(); p2.space_before = Pt(14)
    p2.text = "AI-Assisted Scan-to-BIM for Native Revit"
    p2.alignment = PP_ALIGN.LEFT
    r2 = p2.runs[0]; r2.font.size = Pt(22); r2.font.color.rgb = RGBColor(0xB0,0xD4,0xF1)
    p3 = tf.add_paragraph()
    p3.text = "A Hybrid Framework for Raw Indoor Point Cloud Interpretation"
    p3.alignment = PP_ALIGN.LEFT
    r3 = p3.runs[0]; r3.font.size = Pt(18); r3.font.color.rgb = RGBColor(0x85,0xB2,0xD9)
    # Team / supervisor / department (TODO placeholders)
    for label in ["Team: TODO — team member names",
                  "Supervisor: TODO — supervisor name",
                  "Department / Program: TODO — department, institution, year"]:
        pt = tf.add_paragraph(); pt.space_before = Pt(6)
        pt.text = label; pt.alignment = PP_ALIGN.LEFT
        rt = pt.runs[0]; rt.font.size = Pt(14); rt.font.color.rgb = RGBColor(0xC8,0xD8,0xE8)
    # Bottom-left label
    tb2 = txb(sl, 0.8, 6.9, 8.0, 0.5)
    tf2 = tb2.text_frame
    p4 = tf2.paragraphs[0]
    p4.text = "Graduation Project  ·  Computer Science  ·  2026"
    r4 = p4.runs[0]; r4.font.size = Pt(12); r4.font.color.rgb = WHITE
    # Hero visual placeholder (right side)
    add_img(sl, placeholder_img("HERO IMAGE",
        "Split-screen: raw coloured point cloud on the left transitioning "
        "into a clean Revit 3D model on the right — the core 'scan to BIM' "
        "story. Animated particle-to-geometry transition if possible."),
        8.05, 1.55, width=4.55)

    # ===== SECTION 1: PROBLEM =====
    section_divider("The Problem", "Why does Scan-to-BIM matter and why is it hard?")

    # Slide: The Gap
    content_slide("What Is Scan-to-BIM and Why Does It Matter?", [
        "Point clouds — the raw output of LiDAR scanners — are millions of 3D points with no semantic meaning",
        "BIM (Building Information Modelling) — the structured digital twin used throughout a building's lifecycle",
        "Scan-to-BIM = converting raw point cloud → intelligent, actionable BIM model",
        "",
        "Critical for:",
        "  · Existing buildings that predate BIM (renovation, heritage, O&M)",
        "  · Construction verification against design intent",
        "  · Facility management and digital handover",
        "",
        "\"For applying BIM in the O&M management, the availability of the as-built BIM",
        " is considered a key prerequisite.\"",
        "  — survey by K. You et al., Automation in Construction 182 (2026), citing Schönfelder et al. (2023)",
    ])

    # Slide: As-Built vs As-Designed
    content_slide("The As-Built vs. As-Designed Gap", [
        "Ideal lifecycle: design BIM → construction → as-built BIM handover",
        "Reality: constant changes, delays, and incomplete records break this chain",
        "",
        "For existing buildings (pre-BIM era) — no as-designed BIM exists at all",
        "",
        "\"There are often many deviations between the as-designed BIM and the as-built BIM.",
        " For existing buildings… they may not have as-designed BIM or even CAD drawings.\"",
        "  — survey by K. You et al., Automation in Construction 182 (2026), citing Akcamete et al. (2010); Jung et al. (2014); Usmani et al. (2020)",
        "",
        "Scan-to-BIM is the primary method for creating as-built BIMs from physical reality",
    ], placeholder=("DIAGRAM",
        "Lifecycle timeline: design BIM -> construction -> as-built handover, "
        "with the chain visibly breaking (delays, changes, no records). "
        "For existing buildings: 'no BIM exists' state."))

    # Slide: Human Cost + pie chart
    content_slide("The Human Cost: Manual Scan-to-BIM Fails at Scale", [
        "Today's industry standard: scan in field → process in software → model by hand",
        "Tools: CloudCompare / Realworks (processing) → ReCap / CloudWorx / SketchUp (modelling)",
        "",
        "\"The whole manual process may cost around 20 h/m²,",
        " as well as it requires the participation of professionally trained personnel,",
        " which is labor-intensive and prone to error.\"",
        "  — survey by K. You et al., Automation in Construction 182 (2026), citing Jung et al. (2014); Usmani et al. (2020); Dobrucali et al. (2024)",
    ], image_stream=chart_lifecycle_pie(), img_left=7.8, img_top=1.25, img_w=5.2, two_col_break=7.7)

    # Slide: Pain Points table
    sl = s()
    header_bar(sl, "Scan-to-BIM Current Pain Points")
    img = chart_lifecycle_pie()  # reuse as decoration? No, let's do a table here
    tb2 = txb(sl, 0.3, 1.38, W-0.6, 5.8)
    tf2 = tb2.text_frame; tf2.word_wrap = True
    rows_data = [
        ("20 h/m² manual labour", "Prohibitive cost — a 500 m² building = 10,000 hours"),
        ("Trained specialists required", "Not scalable — every room needs an expert"),
        ("Error-prone by nature", "BIM quality depends entirely on operator skill"),
        ("No as-built BIM for existing stock", "Blocks FM, renovation, permit compliance"),
        ("Tools require licenses + expertise", "High barrier to adoption for smaller firms"),
    ]
    first = True
    for pain, impact in rows_data:
        if first: p = tf2.paragraphs[0]; first = False
        else: p = tf2.add_paragraph()
        p.text = f"▶  {pain}"
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(15); r.font.bold = True; r.font.color.rgb = NAVY
        p.space_before = Pt(8)
        p2 = tf2.add_paragraph()
        p2.text = f"       {impact}"
        r2 = p2.runs[0] if p2.runs else p2.add_run()
        r2.font.size = Pt(13); r2.font.color.rgb = MID
        p2.space_after = Pt(4)

    # Slide: Project Objectives & Scope
    content_slide("Project Objectives & Scope", [
        "**Objectives (what we set out to build):**",
        "  1. Automate raw-scan → Revit — unlabelled .xyz/.e57 → native Revit elements, no manual modelling",
        "  2. Hybrid classification — fuse geometric rules with deep learning; neither trusted blindly",
        "  3. Bounded LLM assistance — clear the review backlog + accept NL constraints, no geometry authority",
        "  4. Human-in-the-loop safety — every ambiguous element reviewable; nothing drawn without approval",
        "  5. Local-first / offline — entire pipeline (incl. AI) on the user's machine, no cloud, no data egress",
        "",
        "**In scope:**",
        "  Single-room indoor scans → walls, floors, ceilings, doors, windows, columns, beams",
        "  Native Revit element creation, review UI, AI chat, constraint injection",
        "",
        "**Out of scope (explicitly):**",
        "  MEP (mechanical/electrical/plumbing) · multi-room registration",
        "  furniture / movable objects (treated as clutter) · outdoor / façade reconstruction",
    ])

    # ===== SECTION 2: COMPETITORS =====
    section_divider("The Competitive Landscape")

    # Slide: Competitors
    content_slide("Existing Solutions in the Market", [
        "**Commercial tools:**",
        "  Autodesk ReCap — point cloud to Revit, limited automation, still requires manual modelling",
        "  Leica CloudWorx — Revit/AutoCAD plugin for point cloud overlay, manual extraction",
        "  FARO Scene — registration and noise processing, no semantic output",
        "  NavVis — indoor mapping with basic floor plan extraction",
        "  Matterport — visual 3D capture, basic floorplan, no native Revit",
        "  Aurivus — automated room scan interpretation; cloud-based, proprietary, no native Revit",
        "",
        "**Research / emerging:**",
        "  BIMStruct3D (2026) — hybrid deep learning pipeline, not a native Revit product",
        "",
        "**Gap across all competitors:**",
        "  None offer native Revit element creation driven by geometric rules + deep learning fusion",
        "  None integrate an LLM review layer with natural-language constraint control",
        "  None run fully locally with a SaaS-ready WebView2 UI",
    ])

    # Slide: Our Differentiators (comparison table chart)
    sl = s()
    header_bar(sl, "Why Scan-To-BIM Studio? Our Differentiators")
    add_img(sl, chart_competitor_table(), 0.25, 1.3, width=W-0.5)

    # ===== SECTION 3: MARKET =====
    section_divider("Market Opportunity")

    # Slide: Market Uses
    content_slide("Who Needs This and Why", [
        "**Construction Phase**",
        "  Progress monitoring, as-built quality inspection, structural element verification",
        "",
        "**Renovation / Heritage**",
        "  No original BIM or drawings → scan is the only source of truth",
        "  Fast room-level reconstruction for permit documentation",
        "",
        "**Facility Management (FM) & O&M**",
        "  Accurate room dimensions → space management",
        "  Element inventory → maintenance scheduling and compliance auditing",
        "",
        "**Real Estate & Quantity Surveying**",
        "  Fast, verifiable area calculations from scan data",
        "  Automated material takeoffs from classified elements",
        "",
        "Scope: structural envelope only — walls, floors, ceilings, doors, windows, columns, beams",
    ])

    # Slide: Market size bar chart
    sl = s()
    header_bar(sl, "Market Size Context")
    add_img(sl, chart_market_bar(), 0.4, 1.35, width=6.5)
    tb3 = txb(sl, 7.2, 1.5, 5.7, 5.5)
    tf3 = tb3.text_frame; tf3.word_wrap = True
    bullets = [
        "Global BIM market → $15B+ by 2029",
        "",
        "LiDAR hardware cost dropping sharply:",
        "  iPhone/iPad LiDAR, mid-range scanners < $10k",
        "",
        "UK BIM Mandate, EU BIM adoption — regulatory tailwind",
        "",
        "Largest unmet demand:",
        "  Existing building stock — billions of m² with no digital twin",
        "",
        "Our positioning: raw .e57 / .xyz scan",
        "→ reviewed Revit model in one workflow,",
        "   fully local, no cloud dependency",
    ]
    first = True
    for b in bullets:
        if first: p = tf3.paragraphs[0]; first = False
        else: p = tf3.add_paragraph()
        p.text = b
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(13); r.font.color.rgb = DARK if not b.startswith("Our") else NAVY
        r.font.bold = b.startswith("Our") or b.startswith("Largest")
        p.space_after = Pt(3)

    # ===== SECTION 4: STANDARD PROCESS =====
    section_divider("The Standard Scan-to-BIM Process")

    # Slide: Standard process + flow diagram
    sl = s()
    header_bar(sl, "The Standard Scan-to-BIM Workflow (Industry View)")
    add_img(sl, chart_process_flow(), 0.3, 1.38, width=W-0.6, height=2.2)
    tb4 = txb(sl, 0.3, 3.75, W-0.6, 3.5)
    tf4 = tb4.text_frame; tf4.word_wrap = True
    quote_lines = [
        "\"Data cleaning and downsampling form a critical step. Data cleaning aims to remove noise,",
        "erroneous points and redundant data... semantic segmentation is conducted to identify",
        "various architectural elements... adding semantic information to the geometric data.",
        "The final stage involves converting the 3D point clouds into a BIM model through parametric modelling.\"",
        "",
        "   — survey by K. You et al., Automation in Construction 182 (2026), citing Qiu et al. (2022);",
        "      Rocha et al. (2020); Acosta et al. (2022); Zhao et al. (2023); Morbidoni et al. (2020)",
    ]
    first = True
    for line in quote_lines:
        if first: p = tf4.paragraphs[0]; first = False
        else: p = tf4.add_paragraph()
        p.text = line; p.alignment = PP_ALIGN.LEFT
        r = p.runs[0] if p.runs else p.add_run()
        is_cite = line.startswith("   —") or line.lstrip().startswith("Rocha")
        r.font.size = Pt(12.5)
        r.font.italic = not is_cite
        r.font.color.rgb = MID if not is_cite else NAVY
        r.font.bold = is_cite

    # Slide: Semantic Segmentation Challenge
    content_slide("The Semantic Segmentation Challenge", [
        "Semantic segmentation = labelling every point with its building element class",
        "Classes: Wall, Floor, Ceiling, Door, Window, Column, Beam, Clutter",
        "",
        "Two major approaches:",
        "  Rule-based (geometric) — fast, deterministic, no training data needed; brittle on complex geometry",
        "  Deep learning — generalises better, needs labelled training data, can be a black box",
        "",
        "State of the art → hybrid fusion of both",
        "",
        "\"In real-world scenarios, building point clouds are often incomplete due to factors such as",
        " the limitations of scanning technology, human error and environmental conditions like",
        " lighting, occlusion, and material reflectivity.\"",
        "  — BIMStruct3D (2026)",
        "",
        "This is exactly why neither approach alone is sufficient.",
    ], placeholder=("DIAGRAM",
        "Split comparison: rule-based (geometric) vs deep-learning approaches "
        "with their pros/cons, plus an example of an incomplete / occluded "
        "real-world scan that defeats either approach alone."))

    # Slide: Point cloud capture hardware
    sl = s()
    header_bar(sl, "Where Does the Input Come From? Point Cloud Capture",
               "LiDAR (Light Detection and Ranging)")
    add_img(sl, chart_hardware_table(), 0.3, 1.35, width=8.5)
    add_img(sl, placeholder_img("PHOTO",
        "A real LiDAR scanner (e.g. Leica BLK360 / FARO) beside a raw "
        "point-cloud render of a scanned room. Optionally show .e57 and "
        ".xyz file icons."), 0.6, 4.05, width=3.0)
    tb5 = txb(sl, 9.1, 1.4, 3.9, 5.8)
    tf5 = tb5.text_frame; tf5.word_wrap = True
    hw_notes = [
        "**Supported formats:**",
        "",
        ".e57 — binary industry standard,",
        "carries intensity + RGB.",
        "Sizes: 100MB – 10GB+",
        "",
        ".xyz / .txt — ASCII text,",
        "one point per line, smaller.",
        "",
        "**Our system accepts both.**",
        "",
        "For .e57: fast XYZ preview is",
        "generated while the full",
        "pipeline runs separately.",
    ]
    first = True
    for note in hw_notes:
        if first: p = tf5.paragraphs[0]; first = False
        else: p = tf5.add_paragraph()
        bold = note.startswith("**")
        p.text = note.strip("*"); p.space_after = Pt(3)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(13); r.font.bold = bold; r.font.color.rgb = NAVY if bold else DARK

    # ===== SECTION 5: OUR APPROACH =====
    section_divider("Our Approach", "Stages, Algorithms, and Architecture")

    # Slide: Architecture overview (diagram)
    sl = s()
    header_bar(sl, "Our Architecture at a Glance",
               "Deterministic geometry is never replaced blindly — each stage narrows uncertainty")
    add_img(sl, chart_architecture(), 0.2, 1.28, width=W-0.4)

    # Slide: Technology Stack
    sl = s()
    header_bar(sl, "Technology Stack")
    add_img(sl, chart_tech_stack(), 0.2, 1.3, width=W-0.4)

    # Slide: API & Job Lifecycle (bridge flow + port map)
    sl = s()
    header_bar(sl, "API & Job Lifecycle — How the Pieces Talk",
               "The API bridges UI and pipeline; everything except the final draw goes through it")
    add_img(sl, chart_api_flow(), 0.25, 1.35, width=7.0)
    add_img(sl, chart_port_map(), 7.5, 1.5, width=5.6)
    tb_api = txb(sl, 7.5, 4.7, 5.6, 2.6)
    tf_api = tb_api.text_frame; tf_api.word_wrap = True
    api_notes = [
        "**Config & instructions** ride in the upload form → become the job's PipelineConfig.",
        "**Preview path:** PreviewOnly=true saves the file + queues a fast E57→XYZ preview",
        "without creating a full job — so importing a slow .e57 never locks the output dir.",
        "**Not via API:** AI chat → sidecar :8765 directly; Draw → WebView2 → ExternalEvent.",
    ]
    first = True
    for line in api_notes:
        if first: p = tf_api.paragraphs[0]; first = False
        else: p = tf_api.add_paragraph()
        bold = line.startswith("**")
        p.text = line.strip("*"); p.space_after = Pt(4)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(11.5); r.font.bold = bold; r.font.color.rgb = NAVY if bold else DARK

    # Slide: Stage 1 - Reading
    content_slide("Stage 1: Reading the Point Cloud", [
        "**Supported formats:** .xyz / .txt (ASCII), .e57 (binary LiDAR)",
        "",
        "Input columns parsed:",
        "  3-col: X Y Z   |   4-col: X Y Z Intensity   |   6-col: X Y Z R G B",
        "",
        "E57 specifics:",
        "  Binary format produced by professional scanners (Leica, FARO, Trimble)",
        "  Read via Uncodium.E57 library",
        "  Colour channels extracted (8-bit or 16-bit normalised to byte)",
        "  If no RGB, intensity is mapped to grayscale for the viewer",
        "",
        "Output: In-memory PointCloud object → passed to all downstream stages",
        "",
        "**Key design:** E57 preview conversion happens asynchronously — the viewer shows",
        "a lightweight XYZ preview while the full pipeline job runs separately.",
        "This prevents Windows file-lock conflicts on the output directory.",
    ], placeholder=("DIAGRAM",
        "Point-cloud file column formats (3/4/6/7 col) feeding into one "
        "in-memory PointCloud object; small inset showing .e57 binary -> "
        "fast XYZ preview running in parallel with the full job."))

    # Slide: Stage 2 - Density Reduction + voxel diagram
    sl = s()
    header_bar(sl, "Stage 2: Density Reduction (Voxel Grid Downsampling)",
               "Raw scans: 1M–50M+ points  →  uniform spatial density")
    add_img(sl, chart_voxel_diagram(), 5.0, 1.3, width=8.0)
    tb6 = txb(sl, 0.25, 1.38, 4.65, 5.8)
    tf6 = tb6.text_frame; tf6.word_wrap = True
    ds_lines = [
        "**Algorithm: Voxel Grid Downsampling**",
        "",
        "Divides 3D space into a uniform cubic grid.",
        "Keeps one representative point per voxel.",
        "Produces spatially uniform density.",
        "",
        "Default voxel size: 0.02m (2 cm)",
        "",
        "Additional density control:",
        "  Min distance filter: 0.025m",
        "  SOR: K=20, 2.0σ multiplier",
        "",
        "Outputs:",
        "  *_filtered.xyz — SOR-cleaned",
        "  *_reduced.xyz — voxel-downsampled",
        "  (used in all ML steps)",
    ]
    first = True
    for line in ds_lines:
        if first: p = tf6.paragraphs[0]; first = False
        else: p = tf6.add_paragraph()
        bold = line.startswith("**")
        p.text = line.strip("*"); p.space_after = Pt(3)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(13); r.font.bold = bold; r.font.color.rgb = NAVY if bold else DARK

    # Slide: Stage 3 - Preflight
    content_slide("Stage 3: Scan Quality Preflight", [
        "**Purpose:** Gate the pipeline — reject low-quality scans before expensive stages run",
        "",
        "Metrics evaluated (ml/scan_quality_preflight.py):",
        "  Point density per m³ — is the scan dense enough for region-growing?",
        "  Document coverage (doc_p10) — are there large unscanned voids?",
        "  Z-band detection — can the floor/ceiling plane be confidently estimated?",
        "",
        "Output: *_preflight.json — pass/fail + per-metric scores + Z-band bounds",
        "",
        "**Key insight:**",
        "The floor/ceiling Z-bands derived here become the spatial reference frame",
        "for all subsequent geometric rules.",
        "",
        "A wall that doesn't reach the floor Z-band is treated differently from one that does.",
        "Z-bands anchor every classification decision that follows.",
    ], placeholder=("DIAGRAM",
        "Room cross-section showing the detected floor Z-band and ceiling "
        "Z-band as horizontal bands; a wall spanning floor-to-ceiling vs a "
        "fragment that doesn't reach the floor."))

    # Slide: Stage 4 - Normal Estimation
    content_slide("Stage 4: Normal Estimation (KD-Tree + Local PCA)", [
        "**Why normals matter:** Every geometric rule depends on surface orientation.",
        "A flat horizontal surface = floor or ceiling. A flat vertical surface = wall.",
        "",
        "KD-tree: a spatial index that lets us find the nearest N points to any given point",
        "in milliseconds instead of scanning the whole cloud",
        "",
        "**Algorithm — K=14 nearest neighbours per point:**",
        "  1. Find K=14 nearest neighbours using the KD-tree",
        "  2. Form the local 3×3 covariance matrix",
        "  3. Eigendecomposition → 3 eigenvectors",
        "  4. Eigenvector with SMALLEST eigenvalue = surface normal",
        "  5. Normal flipped toward scanner origin for consistency",
        "",
        "Why K=14? Small enough to be local (not averaging across features),",
        "large enough to suppress single-point noise.",
        "",
        "Output: Per-point normal vector (nx, ny, nz)",
    ], placeholder=("DIAGRAM",
        "A point P with its K=14 nearest neighbours highlighted (KD-tree), "
        "a fitted local plane, and the estimated normal vector arrow "
        "pointing out of the surface."))

    # Slide: Stage 5 - DBSCAN
    content_slide("Stage 5: DBSCAN Noise Removal", [
        "**DBSCAN = Density-Based Spatial Clustering of Applications with Noise**",
        "",
        "Parameters: ε = 0.12m, minPts = 4",
        "",
        "Algorithm:",
        "  If |N_ε(P)| ≥ 4 → P is a core point",
        "  Points reachable from a core point → same cluster",
        "  Points not reachable from any core point → NOISE (removed)",
        "",
        "Effect: Removes floating artefacts, isolated scanner noise,",
        "and vegetation intrusions that would seed spurious segments.",
        "",
        "Threshold rationale:",
        "  ε=0.12m ≈ 6× voxel size → captures sparse-but-connected surfaces",
        "  minPts=4 is conservative — keeps sparse-but-real wall patches",
        "",
        "**Opt-in:** DBSCAN and Statistical Outlier Removal (SOR) are DISABLED by default.",
        "Voxel downsampling already removes most redundancy — these extra denoising",
        "passes are enabled per-run (CLI/API flags) only when a scan is visibly noisy.",
    ], placeholder=("DIAGRAM",
        "DBSCAN illustration: core points (dense, inside epsilon radius), "
        "border points, and isolated NOISE points marked for removal — "
        "show the epsilon circle and minPts=4."))

    # Slide: Stage 6 - Region Growing + diagram
    sl = s()
    header_bar(sl, "Stage 6: Region-Growing Segmentation",
               "Core geometric decomposition — one physical room → multiple surface patches")
    add_img(sl, chart_region_growing(), 7.1, 1.28, width=5.9)
    tb7 = txb(sl, 0.25, 1.38, 6.75, 5.8)
    tf7 = tb7.text_frame; tf7.word_wrap = True
    rg_lines = [
        "Parameters: K=18 neighbours, angle=2.0°,",
        "  min cluster=30 pts, curvature threshold=0.03",
        "",
        "Algorithm:",
        "  1. Sort all points by curvature (ascending)",
        "     → start seeds from smoothest points",
        "  2. For each seed S:",
        "     Find K=18 nearest neighbours",
        "     If angle(normal_S, normal_N) ≤ 2.0° → same segment",
        "     If curvature_N ≤ 0.03 → add to seed queue",
        "  3. Segments < 30 points → discarded as noise",
        "  4. Boundary splits (on by default): colour (Δ≥25),",
        "     orientation (horiz vs vert), plane-offset (≥0.03m)",
        "",
        "**Why 2.0° angle threshold?**",
        "  Tight enough to separate wall from floor at a corner",
        "  Loose enough for slightly curved real-world surfaces",
        "",
        "Output: SegmentCluster[] — each with point indices,",
        "  bounding box, centroid, dominant normal, point count",
    ]
    first = True
    for line in rg_lines:
        if first: p = tf7.paragraphs[0]; first = False
        else: p = tf7.add_paragraph()
        bold = line.startswith("**")
        p.text = line.strip("*"); p.space_after = Pt(2)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(12.5); r.font.bold = bold; r.font.color.rgb = NAVY if bold else DARK

    # Slide: Stage 7 - PCA Features
    content_slide("Stage 7: PCA Feature Extraction per Segment", [
        "Describes each segment with compact geometric numbers — no neural network needed",
        "",
        "Key features computed per segment:",
        "  Planarity = (λ₂−λ₃)/λ₁  → how flat the surface is",
        "  Linearity = (λ₁−λ₂)/λ₁  → how elongated/linear",
        "  Sphericity = λ₃/λ₁       → how blob-like",
        "  Verticality = 1−|normalZ| → how vertical the surface is",
        "  SizeX, SizeY, SizeZ, AreaM2, MinZ, MaxZ, PointCount, MeanRGB",
        "",
        "**Plain explanation:**",
        "Take all points in one segment. Ask: in which directions do they spread in 3D space?",
        "Eigendecomposition finds 3 main spread axes (eigenvectors) + magnitude (eigenvalues λ₁≥λ₂≥λ₃)",
        "",
        "  Flat wall → λ₁ ≈ λ₂ >> λ₃  (spreads in 2 directions, almost nothing perpendicular)",
        "  Column/beam → λ₁ >> λ₂ ≈ λ₃  (spreads along height, little in width)",
        "  Clutter → λ₁ ≈ λ₂ ≈ λ₃  (equal spread in all directions)",
        "",
        "These ratios let us write rules AND sanity-check RandLA predictions.",
    ], text_size=11.5, placeholder=("DIAGRAM",
        "Three point-cloud blobs with their PCA ellipsoids: a flat WALL "
        "(disc, λ1≈λ2>>λ3), a thin COLUMN (cigar, λ1>>λ2≈λ3), and CLUTTER "
        "(sphere, λ1≈λ2≈λ3)."))

    # Slide: Stage 8A - Geometry Rules
    content_slide("Stage 8A: Geometry-Based Classification (Tier-B Rule Classifier)", [
        "**The deterministic backbone — no neural network, fully explainable and auditable**",
        "",
        "Classification targets: Wall, Floor, Ceiling, Door, Window, Column, Beam, Clutter, ReviewRequired",
        "",
        "Key rules from geometric_rules.yaml:",
        "  Wall   — min height 1.5m, |normalZ| ≤ 0.20, planarity ≥ 0.50",
        "  Floor/Ceiling — area ≥ 4.0 m², |normalZ| ≥ 0.85, Z-band tolerance 0.25m",
        "  Door   — height 1.40m–standard, width 0.60–1.40m, max gap from floor 0.20m",
        "  Window — width 0.5–3.0m, sill height ≥ 0.40m, colour contrast ≥ 35 units",
        "  Beam   — max ceiling distance 0.75m, min length 1.2m",
        "  Column — min height 1.6m, span ratio ≥ 0.65 (tall and thin)",
        "",
        "Confidence scoring:",
        "  Final acceptance threshold: ≥ 0.75",
        "  Low-confidence sent to review: < 0.55",
    ], text_size=12, placeholder=("DIAGRAM",
        "Rule-cascade flowchart: a segment flows through checks "
        "(normal orientation -> planarity -> size/height -> Z-band) "
        "branching to Wall / Floor / Ceiling / Door / ... / ReviewRequired."))

    # Slide: Stage 8B - RandLA-Net + flow diagram
    sl = s()
    header_bar(sl, "Stage 8B: RandLA-Net Deep Learning Semantic Segmentation",
               "Pre-trained on Stanford S3DIS (13 indoor classes), max 120k points/pass")
    add_img(sl, chart_randla_pipeline(), 0.25, 1.35, width=W-0.5)
    tb8 = txb(sl, 0.25, 3.2, W-0.5, 4.1)
    tf8 = tb8.text_frame; tf8.word_wrap = True
    rl_lines = [
        "**Why RandLA-Net?**",
        "  Handles very large point clouds efficiently via random point sampling",
        "  Uses Local Feature Aggregation (LFA) to capture multi-scale context",
        "  Does not require voxelisation → preserves raw point geometry",
        "  Pre-trained on S3DIS-13: ceiling, floor, wall, beam, column, window, door, table, chair, sofa, bookcase, board, clutter",
        "",
        "**Chunking:** Cloud > 120k points → multiple passes, up to 64 blocks, predictions merged",
        "**Timeout:** 180 seconds per pass   |   **HTTP interface:** POST /predict_randla on :8000",
    ]
    first = True
    for line in rl_lines:
        if first: p = tf8.paragraphs[0]; first = False
        else: p = tf8.add_paragraph()
        bold = line.startswith("**")
        p.text = line.strip("*"); p.space_after = Pt(4)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(13); r.font.bold = bold; r.font.color.rgb = NAVY if bold else DARK

    # Slide: Stage 8B - Vote Aggregation
    sl = s()
    header_bar(sl, "Stage 8B: RandLA Vote Aggregation — Point-Level → Segment-Level")
    add_img(sl, chart_vote_aggregation(), 0.25, 1.35, width=W-0.5)
    tb9 = txb(sl, 0.25, 5.3, W-0.5, 2.0)
    tf9 = tb9.text_frame; tf9.word_wrap = True
    p = tf9.paragraphs[0]
    p.text = ("RandLA classifies points. Our pipeline works with segments. "
              "For each segment, points vote on a label. "
              "The winning label is accepted only when all three thresholds are met: "
              "coverage ≥ 50%, vote ratio ≥ 65%, mean confidence ≥ 0.60. "
              "Mean confidence = average per-point certainty score across the segment's points "
              "(0=guessing, 1=certain).")
    r = p.runs[0]; r.font.size = Pt(13); r.font.color.rgb = DARK

    # Slide: Stage 9 - Fusion Policy
    sl = s()
    header_bar(sl, "Stage 9: Fusion Policy — Where Geometry and Learning Combine",
               "Neither source blindly wins — cascaded decision rules")
    add_img(sl, chart_fusion_policy(), 0.2, 1.3, width=9.5)
    tb10 = txb(sl, 9.9, 1.4, 3.2, 5.8)
    tf10 = tb10.text_frame; tf10.word_wrap = True
    fp_notes = [
        "Priority classes:",
        "(model takes precedence",
        "when confident enough)",
        "→ Wall, Floor, Door,",
        "   Window, Beam, Column",
        "   (NOT Ceiling)",
        "",
        "Soft model priority:",
        "Vote ≥ 0.30 can override",
        "geometry for priority classes",
        "",
        "Geometry-only door/beam/",
        "column → ReviewRequired",
        "(high false-positive rate",
        "without model confirmation)",
    ]
    first = True
    for note in fp_notes:
        if first: p = tf10.paragraphs[0]; first = False
        else: p = tf10.add_paragraph()
        p.text = note; p.space_after = Pt(2)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(11.5); r.font.color.rgb = NAVY if note.startswith("Priority") or note.startswith("Soft") else DARK
        r.font.bold = note.startswith("Priority") or note.startswith("Soft")

    # Slide: Fusion Audit Trail
    content_slide("Fusion: Evidence Audit Trail", [
        "Every segment classification carries a human-readable evidence summary.",
        "Every decision is traceable — written to *_segment_classifications.csv",
        "",
        "**Pattern A — Model agrees with geometry:**",
        "  \"RandLA accepted as Wall: 72% covered, 81% voted Wall, certainty 0.74.",
        "   Geometry also said Wall. Both agree — label confirmed.\"",
        "",
        "**Pattern B — Geometry said Door, model said otherwise:**",
        "  \"Door rejected: geometry matched a door opening, but RandLA did not predict Door.",
        "   Door detection without model support is unreliable — sent to human review.\"",
        "",
        "**Pattern C — Window confirmed by spatial neighbourhood:**",
        "  \"Window confirmed: nearby segment 0.18m away received Window vote from RandLA.",
        "   Two patches share 87% vertical height overlap — consistent with frame + glazing.",
        "   Confirmed as Window.\"",
    ], text_size=12, placeholder=("MOCKUP",
        "Three styled 'evidence cards' (A/B/C) — each a small panel with the "
        "segment label, a confidence bar, and the plain-language reason text, "
        "like rows from the classifications CSV."))

    # Slide: ReviewRequired Resolution
    content_slide("What Happens to 'ReviewRequired' Elements?", [
        "ReviewRequired = system saying: 'I don't have enough evidence — a human should decide'",
        "",
        "**LLM review pass (Feature 016):**",
        "  Receives all sub-threshold candidates (~20–30 in a typical room)",
        "  Designed to leave only genuinely ambiguous items (target ≤ 7, SC-001 — see Evaluation)",
        "  LLM auto-approves or auto-ignores what it can, with reason string logged",
        "",
        "**User choices per remaining ReviewRequired item:**",
        "  ✅ Approve — 'yes, this is what it looks like, draw it'",
        "  ❌ Reject — 'this is noise or clutter, discard it'",
        "  ✏️  Override category — 'system said Wall but it's actually a Column'",
        "",
        "**The gate:** Draw button is only active when ALL ReviewRequired items are resolved.",
        "The LLM reduces the queue. The human closes it.",
        "Nothing is drawn into Revit without explicit final user approval.",
    ], text_size=12, placeholder=("SCREENSHOT",
        "Studio UI BIM Review table with a ReviewRequired row highlighted, "
        "showing the Approve / Reject / Override-category controls and a "
        "greyed-out 'Draw' button until the queue is cleared."))

    # Slide: Stage 10 - BIM Export
    content_slide("Stage 10: BIM Export — Four Pipeline Artifacts", [
        "1. *_segment_classifications.csv — full per-segment classification table (audit trail)",
        "2. *_semantic_labels.xyz        — coloured point cloud (colour = semantic class)",
        "3. *_bim_handoff.json           — full geometry coordinates + classification per candidate",
        "4. *_ai_revit_review.json       — compact handoff for AI sidecar (controlled schema)",
        "",
        "**The compact handoff principle:**",
        "Each candidate in ai_revit_review.json carries two parts:",
        "  (1) scalar decision signals — ID, category, confidence, source, dimension, point count, flags",
        "  (2) a geometry_for_revit block with the actual coordinates",
        "The sidecar builds a STRIPPED model view from part (1) only — the LLM sees scalars +",
        "a has_executable_geometry boolean, NEVER the coordinates.",
        "After the LLM decides, the sidecar reads geometry_for_revit to build the action plan —",
        "so coordinates exist in the file but are never exposed to the model.",
        "",
        "**Why not IFC?** We implemented it and retired it — element relationships were hard to maintain",
        "correctly at export time, and the exporter produced unnecessary structural scaffolding elements.",
    ], text_size=11.5, placeholder=("DIAGRAM",
        "File-tree of the output folder showing the four artifacts "
        "(*_segment_classifications.csv, *_semantic_labels.xyz, "
        "*_bim_handoff.json, *_ai_revit_review.json) under "
        ".tmp/<Area>/<Room>/IntegratedMode/."))

    # Slide: Stage 11 - AI Sidecar (with sidecar flow diagram)
    sl = s()
    header_bar(sl, "Stage 11: AI Sidecar — The Safety Boundary Between Pipeline and LLM",
               "ml/ollama_revit_sidecar.py")
    add_img(sl, chart_sidecar_flow(), 0.25, 1.38, width=W-0.5, height=2.6)
    tb11 = txb(sl, 0.25, 4.1, W-0.5, 3.25)
    tf11 = tb11.text_frame; tf11.word_wrap = True
    sc_lines = [
        "Contract design philosophy:",
        "  The LLM sees candidates as abstract decision units: \"A wall candidate, 3.2m long, confidence 0.78\"",
        "  The LLM decides: create_wall / create_floor / ignore / review / merge_wall_fragments",
        "  It never receives or emits coordinate values",
        "",
        "Rehydration: after the LLM outputs create_wall for seg_042, the sidecar reads",
        "  seg_042's geometry_for_revit from the handoff → validates → writes action plan",
        "",
        "**The LLM cannot hallucinate geometry.**",
        "Even if it returns a confident but wrong decision, the worst outcome is a review flag —",
        "never a coordinate error drawn into Revit.",
    ]
    first = True
    for line in sc_lines:
        if first: p = tf11.paragraphs[0]; first = False
        else: p = tf11.add_paragraph()
        bold = line.startswith("**")
        p.text = line.strip("*"); p.space_after = Pt(3)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(13); r.font.bold = bold; r.font.color.rgb = NAVY if bold else DARK

    # Slide: What is Ollama?
    sl = s()
    header_bar(sl, "What is Ollama? Local LLM Inference Without the Cloud",
               "Open-weight models served locally via HTTP — no internet, no API key")
    add_img(sl, chart_ollama_flow(), 0.25, 1.35, width=W-0.5, height=2.5)
    tb12 = txb(sl, 0.25, 4.0, W-0.5, 3.35)
    tf12 = tb12.text_frame; tf12.word_wrap = True
    ol_lines = [
        "Most LLMs (ChatGPT, Copilot, Claude) run on remote servers — your data leaves your machine.",
        "Ollama runs the same models locally. Our sidecar calls http://127.0.0.1:11434 — Ollama's local port.",
        "",
        "**Why this matters for AEC / construction:**",
        "  Scan data contains confidential project information (building layouts, client sites)",
        "  Firms subject to data governance policies cannot send floor plan data to cloud AI",
        "  Local inference = no data sovereignty risk — model runs on the user's own GPU/CPU",
        "",
        "Hardware requirements:",
        "  gemma4:12b-QAT → ~10GB VRAM   |   qwen3:8b → ~9GB VRAM",
        "  Both run on a modern gaming GPU or a high-RAM CPU",
        "  VRAM detected automatically — fallback selected transparently",
    ]
    first = True
    for line in ol_lines:
        if first: p = tf12.paragraphs[0]; first = False
        else: p = tf12.add_paragraph()
        bold = line.startswith("**")
        p.text = line.strip("*"); p.space_after = Pt(4)
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(13); r.font.bold = bold; r.font.color.rgb = NAVY if bold else DARK

    # Slide: Stage 12 - LLM Models
    content_slide("Stage 12: The LLM Models", [
        "**Model 1: gemma4:12b-it-QAT** (Primary Planning Model)",
        "  Purpose: Revit action planning, element classification review",
        "  Timeout: 45 seconds per pass",
        "  Output token budget: 8,192 tokens (covers 40 candidates + headroom)",
        "",
        "QAT — Quantisation-Aware Training: trains the model while simulating lower precision,",
        "so it learns to be robust to compression. Result: fits on a consumer GPU while",
        "retaining nearly the same quality as the full-precision version.",
        "",
        "**Model 2: qwen3:8b** (Planning Fallback)",
        "  Activated when gemma4 is unavailable, times out, or returns invalid JSON",
        "  Auto-selected by VRAM detection",
        "",
        "**Model 3: RandLA-Net** (Not an LLM — a point-based deep network)",
        "  Random sampling + Local Feature Aggregation (shared MLPs), no voxelisation",
        "  Pre-trained on Stanford S3DIS, runs locally via Python worker on :8000",
        "",
        "Fallback when Ollama is unreachable: all candidates → ReviewRequired (zero AI, zero crash)",
    ], text_size=11.5, placeholder=("DIAGRAM",
        "VRAM-aware model selection ladder: gemma4:12b-QAT (needs ~10GB) -> "
        "qwen3:8b (~9GB) -> Ollama unreachable -> all candidates to "
        "ReviewRequired. Show RandLA-Net as a separate point-level model."))

    # Slide: Stage 13 - LLM Functions
    content_slide("Stage 13: What the LLM Actually Does", [
        "**Function 1: Element Review & Auto-Approval**",
        "  Receives: category, confidence, classification source, approx. dimension, point count",
        "  Decides: create_wall / create_floor / create_ceiling / merge_wall_fragments / ignore / review",
        "  merge_wall_fragments: region-growing splits one physical wall at corners/occlusions;",
        "    LLM identifies collinear contiguous fragments and merges them → one Revit wall",
        "  Auto-approves confidence ≥ 0.80 (≥ 0.90 for inferred geometry)",
        "  All auto-approvals tagged with LLM reason + confidence in action plan JSON (auditable)",
        "",
        "**Function 2: Natural Language Q&A**",
        "  'What's the difference between a wall candidate and a confirmed wall?'",
        "  'Why was segment 42 downgraded?'",
        "  Out-of-scope questions actively rejected with a redirect to pipeline work",
        "",
        "**Function 3: Processing Constraint Injection**",
        "  User types: 'Process this room but ignore structural elements'",
        "  Sidecar detects exclusion keywords → sets excluded_categories: [Column, Beam]",
    ], text_size=11.5, placeholder=("DIAGRAM",
        "Three labelled icons for the LLM's roles: (1) Element review & "
        "auto-approval, (2) Natural-language Q&A, (3) Constraint injection "
        "(NL instruction -> excluded_categories)."))

    # Slide: Stage 14 - Sidecar Validation
    content_slide("Stage 14: Sidecar Validation & Safety Gates", [
        "Before any action plan is written, five gates run in sequence:",
        "",
        "  1. Schema validation — LLM output parsed as Pydantic AiDecisionPlan model",
        "     Invalid JSON → retry or fallback to qwen3:8b",
        "",
        "  2. Source ID validation — every source_id in LLM response must exist in input",
        "     Unknown IDs discarded, affected candidate routed to review",
        "",
        "  3. Completeness check — every input candidate must have a corresponding decision",
        "     Missing ones auto-routed to review",
        "",
        "  4. Truncation detection — incomplete JSON (mid-stream cut) →",
        "     all unresolved candidates → review",
        "",
        "  5. Timeout: 60-second hard limit — breach → partial results flushed, remainder → review",
        "",
        "**Deterministic bypass (strong candidates):**",
        "  Segments classified as strong_wall/floor/ceiling_candidate bypass the LLM entirely",
        "  100% deterministic — unaffected by LLM availability",
    ], text_size=11.5, placeholder=("DIAGRAM",
        "A funnel of the 5 safety gates in sequence (schema -> source-id -> "
        "completeness -> truncation -> timeout); anything failing a gate "
        "drops to 'review'. Side branch: strong candidates bypass entirely."))

    # Slide: Stage 15 - Revit Add-In
    content_slide("Stage 15: Revit Add-In Architecture", [
        "**Why ExternalEvent? The Revit thread constraint:**",
        "Only one thread can modify the Revit model at a time — the main Revit thread.",
        "A web browser (React in WebView2) runs in a separate process and cannot call Revit directly.",
        "",
        "ExternalEvent = a queue mechanism: 'when Revit is idle, run this function on the main thread.'",
        "",
        "Component stack:",
        "  Revit Ribbon → opens WPF window (modeless, reusable)",
        "    └── WebView2 (embeds React Studio UI)",
        "    └── Draw request queue (prevents duplicate concurrent draws)",
        "    └── ExternalEvent (Revit's async trigger mechanism)",
        "    └── Service supervision (PointCloudPipeline.Api + Ollama sidecar)",
        "",
        "WebView2 message 'draw_action_plan' → WPF validates → queues → raises ExternalEvent",
        "IExternalEventHandler.Execute() on Revit main thread:",
        "  re-validates document, action plan, approvals, schema version, identity",
        "  opens Revit Transaction → creates native Wall / Floor / Ceiling / Door / Column",
        "",
        "After draw: revit_execution_result.json records success/failure per element by Revit ID",
        "React UI polls for this and shows a per-element status report.",
    ], text_size=11, placeholder=("DIAGRAM",
        "Threading diagram: browser/WebView2 process (cannot touch Revit) -> "
        "'draw_action_plan' msg -> WPF host queue -> ExternalEvent -> Revit "
        "MAIN thread Transaction -> native elements. Stress the thread boundary."))

    # Slide: The Last Mile — segment to Revit params
    content_slide("The Last Mile: From Geometry Segment to Revit Element", [
        "The LLM says create_wall for segment 042. Revit needs precise numeric parameters.",
        "",
        "The C# pipeline pre-computes Revit-ready geometry for every candidate BEFORE the LLM",
        "runs, writing it as the **geometry_for_revit** block inside the ai_revit_review.json handoff.",
        "",
        "For a Wall, Revit needs:",
        "  Start point (X, Y) — segment bounding box, longest axis endpoints",
        "  End point (X, Y)   — same",
        "  Height             — MaxZ − MinZ of segment",
        "  Base constraint    — Z-band from preflight (floor level)",
        "  Wall type          — default structural wall family",
        "",
        "For a Floor / Ceiling, Revit needs:",
        "  Boundary polygon — segment XY footprint convex hull",
        "  Level            — Z-band from preflight",
        "  Offset           — mean Z of segment",
        "",
        "**The LLM never computes or modifies geometry.**",
        "It only decides whether to draw. The how is always deterministic.",
    ], text_size=12, placeholder=("DIAGRAM",
        "Mapping diagram: a geometry segment's bounding box -> Revit Wall "
        "parameters (start/end point, height, base level, type); and a "
        "footprint polygon -> Floor/Ceiling (boundary, level, offset)."))

    # Slide: Stage 16 - React Studio UI
    content_slide("Stage 16: The React Studio UI", [
        "**Built with:** React 19, TypeScript, Vite, Three.js, Tailwind",
        "",
        "User workflow:",
        "  1. Import — drag/drop .xyz or .e57 file",
        "  2. Preview — Three.js point cloud viewer",
        "     (immediate for .xyz; async E57→XYZ conversion for .e57)",
        "  3. Process — triggers full pipeline via API, polls job status",
        "  4. Review — Raw / Segmented / Classified view tabs + BIM table",
        "  5. AI Chat — natural language Q&A and constraint injection",
        "  6. Approve — confirm the reviewed action plan",
        "  7. Draw — sends draw_action_plan message to Revit via WebView2",
        "",
        "**SaaS-ready design:**",
        "  The full UI runs in a browser — WebView2 is just a host",
        "  The same UI works standalone pointed at the API",
        "  API authentication: X-Api-Key → extensible to multi-tenant token auth",
        "  The Revit add-in is one possible 'draw backend' — UI is fully decoupled",
    ], text_size=12, placeholder=("SCREENSHOT",
        "Full Studio UI with labelled panels: import/preview area, the "
        "Three.js point-cloud viewer, the Raw/Segmented/Classified tabs, "
        "the BIM review table, and the AI chat panel."))

    # Slide: Three View Modes
    sl = s()
    header_bar(sl, "The Three Progressive View Modes",
               "Same room scan — three increasingly interpreted layers")
    add_img(sl, chart_three_views(), 0.15, 1.28, width=W-0.3, height=4.0)
    tb13 = txb(sl, 0.25, 5.45, W-0.5, 1.9)
    tf13 = tb13.text_frame; tf13.word_wrap = True
    p = tf13.paragraphs[0]
    p.text = ("Raw → Segmented demonstrates that geometry decomposition happens before any AI.  "
              "Segmented → Classified demonstrates that semantic labels are layered on top of geometric patches.  "
              "A viewer immediately understands: every decision traces back to a geometric patch, "
              "which traces back to the original scan.")
    r = p.runs[0]; r.font.size = Pt(13.5); r.font.color.rgb = DARK
    p2 = tf13.add_paragraph()
    p2.text = ("[VISUAL: the panels above are placeholder renders — replace with real "
               "Raw / Segmented / Classified screenshots of the same room if available.]")
    r2 = p2.runs[0]; r2.font.size = Pt(11); r2.font.italic = True; r2.font.color.rgb = BLUE

    # ===== SECTION 6: END-TO-END & DEMO =====
    section_divider("End-to-End Summary & Demo")

    # Slide: End-to-End Summary + processing time chart
    sl = s()
    header_bar(sl, "End-to-End Pipeline Summary")
    add_img(sl, chart_processing_time(), 6.5, 4.0, width=6.5)
    code_lines = [
        ".xyz / .e57 → Read → Downsample (voxel 2cm) → Preflight (Z-bands)",
        "           → Normals (K=14 KNN-PCA) → DBSCAN noise (ε=0.12m)",
        "           → Region-Growing (K=18, 2°, min 30pts)",
        "           → PCA descriptors per segment",
        "           → Geometry rules (wall≥1.5m, floor≥4m², conf≥0.75)",
        "           → RandLA-Net (S3DIS-13, 120k pts/pass, 3 thresholds)",
        "           → Fusion Policy (priority rules + soft model override)",
        "           → BIM handoff JSON (compact, no coords in LLM)",
        "           → Sidecar: gemma4:12b → qwen3:8b fallback (60s timeout)",
        "           → Revit ExternalEvent → validated transaction",
        "           → Native Revit walls / floors / ceilings / openings",
    ]
    rect = sl.shapes.add_shape(1, Inches(0.25), Inches(1.35), Inches(6.0), Inches(5.9))
    rect.fill.solid(); rect.fill.fore_color.rgb = RGBColor(0x1E, 0x1E, 0x2E)
    rect.line.fill.background()
    tb14 = txb(sl, 0.35, 1.45, 5.8, 5.7)
    tf14 = tb14.text_frame; tf14.word_wrap = True
    first = True
    for line in code_lines:
        if first: p = tf14.paragraphs[0]; first = False
        else: p = tf14.add_paragraph()
        p.text = line
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(10.5); r.font.name = "Courier New"
        r.font.color.rgb = RGBColor(0xA8, 0xE0, 0xFF)
        p.space_after = Pt(2)

    # Slide: Demo
    content_slide("Demo", [
        "**Suggested demo flow:**",
        "",
        "  1. Open Scan-To-BIM Studio inside Revit",
        "  2. Import a real room .e57 scan → show E57→XYZ preview conversion",
        "  3. Click Process → watch pipeline progress in UI",
        "  4. Switch to Classified view → point cloud coloured by semantic class",
        "  5. Type in chat: 'ignore structural elements for this room'",
        "  6. Review the BIM table — confirm auto-approved elements,",
        "     manually resolve one ReviewRequired item",
        "  7. Click Draw → Revit creates native walls, floor, ceiling",
        "  8. Show the Revit model and compare to point cloud overlay",
        "",
        "Backup: Pre-recorded video of full flow (use if live demo fails)",
    ], text_size=12, placeholder=("SCREENSHOT / VIDEO",
        "A still from the live demo: the finished Revit model overlaid on "
        "the original point cloud (walls/floor/ceiling aligned). Or embed "
        "the backup demo video here."))

    # ===== SECTION: EVALUATION & VALIDATION =====
    section_divider("Evaluation & Validation", "Correctness · Accuracy · Behaviour")

    # Slide: How We Validate
    content_slide("How We Validate the System", [
        "**1. Correctness — automated test suite (runs on every change)**",
        "  C# (xUnit): region growing, rule classifier, RandLA vote aggregation,",
        "  geometry-plausibility, fusion policy, BIM export, Revit review, E57 I/O",
        "  Python (pytest): ground-truth evaluator, Ollama sidecar planning,",
        "  room-shell topology, action-plan review & execution preview",
        "",
        "**2. Accuracy — ground-truth evaluation**",
        "  ml/evaluate_ground_truth.py compares segment labels against",
        "  researcher-labelled clouds → per-class precision, recall, F1,",
        "  confusion matrix, coverage",
        "  TODO: report measured scores on the chosen test rooms",
        "",
        "**3. Behaviour — Feature 016 success criteria (targets) →**",
    ], image_stream=chart_eval_criteria(), two_col_break=6.9, img_top=2.7)

    # Slide: Expected Outputs
    sl = s()
    header_bar(sl, "Expected Outputs — What a Run Produces",
               "A complete, inspectable trail for every processed room")
    add_img(sl, chart_expected_outputs(), 0.3, 1.4, width=W-0.6)
    tb_eo = txb(sl, 0.3, 6.55, W-0.6, 0.8)
    tf_eo = tb_eo.text_frame; tf_eo.word_wrap = True
    p = tf_eo.paragraphs[0]
    p.text = ("End-state deliverable: a Revit model whose elements can be overlaid on the "
              "original point cloud for visual verification.")
    r = p.runs[0]; r.font.size = Pt(13); r.font.bold = True; r.font.color.rgb = NAVY

    # ===== SECTION 7: EXPANSION =====
    section_divider("Current Limitations & Future Directions")

    # Slide: Limitations
    content_slide("Current Limitations", [
        "**Scan quality dependency:**",
        "  Partially scanned rooms, heavy occlusion → reduce segmentation quality",
        "  RandLA predictions unreliable on very sparse or noisy scans",
        "",
        "**Single-room scope:**",
        "  Current pipeline processes one room at a time",
        "  Multi-room batch, registration across rooms, building-level coordination: not yet implemented",
        "",
        "**RandLA training data:**",
        "  Pre-trained on S3DIS — a US academic indoor dataset",
        "  May not generalise to all architectural styles",
        "  (Middle Eastern construction, industrial spaces, heritage buildings)",
        "",
        "**LLM reasoning limits:**",
        "  LLM cannot see coordinates — reasons only from scalar signals",
        "  Truly ambiguous geometry requires human review regardless",
        "",
        "**Scope boundary:**",
        "  MEP (Mechanical, Electrical, Plumbing) is OUT OF SCOPE",
        "  Pipeline covers structural envelope only",
    ])

    # Slide: Future Directions
    content_slide("Future Research Directions", [
        "**1. Joint dataset training for better generalisation:**",
        "  Train on S3DIS + ScanNet + ArKitScenes + Middle Eastern building data",
        "  Prevents overfitting to a single scanner or dataset",
        "",
        "**2. Multi-room registration pipeline:**",
        "  Register adjacent room scans via ICP or feature matching",
        "  Build a full-floor BIM in one pipeline run",
        "",
        "**3. LLM with spatial topology context (Feature 016 roadmap):**",
        "  Current LLM sees only scalar signals",
        "  Future: provide spatial signals (adjacent walls, room boundary) for richer reasoning",
        "",
        "**4. Cloud deployment of the pipeline API:**",
        "  API authentication already key-based → ready for multi-tenant cloud hosting",
        "  Revit add-in becomes a thin draw client; processing on cloud backend",
        "",
        "**5. Mobile capture integration:**",
        "  iPad/iPhone LiDAR → .e57 via Polycam, Matterport, FARO Scene Mobile",
        "  Pipeline already supports .e57 natively — low barrier to mobile workflow",
    ])

    # Slide: Research Positioning
    sl = s()
    header_bar(sl, "Research Context & Positioning (vs. 2026 Literature)")
    add_img(sl, chart_research_positioning(), 0.2, 1.3, width=W-0.4)

    # ===== CONCLUSION =====
    section_divider("Conclusion")

    # Slide: Conclusion
    sl = blank_slide(prs)
    set_bg(sl, NAVY)
    rect = sl.shapes.add_shape(1, Inches(0), Inches(H-0.6), Inches(W), Inches(0.6))
    rect.fill.solid(); rect.fill.fore_color.rgb = GREEN; rect.line.fill.background()
    tb15 = txb(sl, 0.5, 0.3, W-1.0, 6.8)
    tf15 = tb15.text_frame; tf15.word_wrap = True
    conclusion_lines = [
        ("What We Built", True, WHITE, 30),
        ("A complete Scan-to-BIM system: raw point cloud → reviewed native Revit elements.", False, RGBColor(0xB0,0xD4,0xF1), 16),
        ("No manual modelling. No cloud dependency. No specialist required.", False, RGBColor(0xB0,0xD4,0xF1), 16),
        ("", False, WHITE, 10),
        ("Three Technical Contributions", True, WHITE, 22),
        ("1  Cascaded hybrid classification — deterministic geometric rules fused with", False, RGBColor(0xB0,0xD4,0xF1), 14),
        ("   RandLA-Net via per-segment vote aggregation and fusion policy.", False, RGBColor(0xB0,0xD4,0xF1), 14),
        ("2  Safety-first LLM integration — LLM sees only scalar signals, never coordinates.", False, RGBColor(0xB0,0xD4,0xF1), 14),
        ("   The worst outcome is a review flag, never a corrupt Revit model.", False, RGBColor(0xB0,0xD4,0xF1), 14),
        ("3  SaaS-extensible Revit add-in — React/WebView2 UI runs in Revit and standalone.", False, RGBColor(0xB0,0xD4,0xF1), 14),
        ("", False, WHITE, 10),
        ("What It Is Built To Deliver (design targets — see Evaluation)", True, WHITE, 19),
        ("  Raw file → reviewed Revit model in one workflow (target: minutes/room — TODO measure)", False, GREEN, 14),
        ("  Review queue shrunk from ~20–30 to ≤7 items (target SC-001 — TODO measure)", False, GREEN, 14),
        ("  Fully local — no cloud account, no data leaves the machine (architectural fact)", False, GREEN, 14),
        ("", False, WHITE, 8),
        ("The core insight: neither geometric rules nor deep learning alone is sufficient.", False, RGBColor(0xE0,0xE0,0xE0), 13),
        ("The value is in the fusion — and in bounding what the AI is allowed to do.", False, RGBColor(0xE0,0xE0,0xE0), 13),
    ]
    first = True
    for text, bold, color, fsize in conclusion_lines:
        if first: p = tf15.paragraphs[0]; first = False
        else: p = tf15.add_paragraph()
        p.text = text
        r = p.runs[0] if p.runs else p.add_run()
        r.font.size = Pt(fsize)
        r.font.bold = bold
        r.font.color.rgb = color
        p.space_after = Pt(2)

    # Slide: Project Timeline (appendix — TODO placeholders)
    sl = s()
    header_bar(sl, "Project Timeline & Phases",
               "TODO: fill in actual dates / durations from your own records")
    add_img(sl, chart_timeline(), 0.3, 1.6, width=W-0.6)

    return prs


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------
if __name__ == "__main__":
    import os
    import time
    prs = new_prs()
    build(prs)
    out = os.path.join(os.path.dirname(__file__), "graduation-presentation.pptx")
    try:
        prs.save(out)
    except PermissionError:
        # Target is open (e.g. in PowerPoint) and locked — save to a timestamped fallback.
        stamp = time.strftime("%Y%m%d-%H%M%S")
        out = os.path.join(os.path.dirname(__file__), f"graduation-presentation-{stamp}.pptx")
        prs.save(out)
        print("NOTE: graduation-presentation.pptx was locked (open in PowerPoint).")
    print(f"Saved: {out}")
    print(f"Slides: {len(prs.slides)}")
