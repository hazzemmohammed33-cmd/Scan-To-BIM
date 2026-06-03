from __future__ import annotations

import re
import shutil
from pathlib import Path

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Inches, Pt, RGBColor


REPORT_PATH = Path(r"C:\Users\KTS\Desktop\Final Presentation\Scan_to_BIM_Final_Report.docx")
ABSTRACT_PATH = Path(r"C:\Users\KTS\Desktop\Final Presentation\Scan_to_BIM_Studio_Abstract.docx")
LOGO_PATH = Path(
    r"C:\Users\KTS\Desktop\Final Presentation\png-transparent-international-institute-of-information-technology-hyderabad-logo-international-institute-of-information-technology-bhubaneswar-others-ffflogo-information-technology.png"
)
BACKUP_PATH = REPORT_PATH.with_name("Scan_to_BIM_Final_Report.backup_before_refine.docx")

CITE_BLUE = RGBColor(0x4F, 0x81, 0xBD)
BODY_FONT = "Calibri"
BODY_SIZE = Pt(10.5)
SMALL_SIZE = Pt(9.5)


def set_run_font(run, *, size=BODY_SIZE, bold=False, italic=False, color=None) -> None:
    run.font.name = BODY_FONT
    run._element.rPr.rFonts.set(qn("w:eastAsia"), BODY_FONT)
    run.font.size = size
    run.bold = bold
    run.italic = italic
    if color is not None:
        run.font.color.rgb = color


def add_page_number(paragraph) -> None:
    run = paragraph.add_run()
    set_run_font(run, size=SMALL_SIZE)
    fld_char_begin = OxmlElement("w:fldChar")
    fld_char_begin.set(qn("w:fldCharType"), "begin")
    instr_text = OxmlElement("w:instrText")
    instr_text.set(qn("xml:space"), "preserve")
    instr_text.text = " PAGE "
    fld_char_end = OxmlElement("w:fldChar")
    fld_char_end.set(qn("w:fldCharType"), "end")
    run._r.append(fld_char_begin)
    run._r.append(instr_text)
    run._r.append(fld_char_end)


def set_section_columns(section, count: int, *, space_twips: int = 360) -> None:
    sect_pr = section._sectPr
    cols = sect_pr.xpath("./w:cols")
    if cols:
        cols_el = cols[0]
    else:
        cols_el = OxmlElement("w:cols")
        sect_pr.append(cols_el)
    cols_el.set(qn("w:num"), str(count))
    cols_el.set(qn("w:space"), str(space_twips))


def add_paragraph_border(paragraph, *, position: str = "bottom", color: str = "B7B7B7") -> None:
    p_pr = paragraph._p.get_or_add_pPr()
    p_bdr = p_pr.find(qn("w:pBdr"))
    if p_bdr is None:
        p_bdr = OxmlElement("w:pBdr")
        p_pr.append(p_bdr)
    border = OxmlElement(f"w:{position}")
    border.set(qn("w:val"), "single")
    border.set(qn("w:sz"), "6")
    border.set(qn("w:space"), "4")
    border.set(qn("w:color"), color)
    p_bdr.append(border)


def configure_document(doc: Document) -> None:
    section = doc.sections[0]
    section.top_margin = Inches(0.7)
    section.bottom_margin = Inches(0.65)
    section.left_margin = Inches(0.72)
    section.right_margin = Inches(0.72)
    section.header_distance = Inches(0.28)
    section.footer_distance = Inches(0.28)
    section.different_first_page_header_footer = True

    normal = doc.styles["Normal"]
    normal.font.name = BODY_FONT
    normal._element.rPr.rFonts.set(qn("w:eastAsia"), BODY_FONT)
    normal.font.size = BODY_SIZE


def configure_header_footer(doc: Document) -> None:
    first = doc.sections[0]

    header = first.header.paragraphs[0]
    header.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    header.paragraph_format.space_after = Pt(0)
    run = header.add_run("Scan to BIM Studio")
    set_run_font(run, size=SMALL_SIZE, italic=True, color=CITE_BLUE)

    first_header = first.first_page_header.paragraphs[0]
    first_header.clear()

    footer = first.footer.paragraphs[0]
    footer.alignment = WD_ALIGN_PARAGRAPH.CENTER
    footer.paragraph_format.space_after = Pt(0)
    add_page_number(footer)

    first_footer = first.first_page_footer.paragraphs[0]
    first_footer.alignment = WD_ALIGN_PARAGRAPH.CENTER
    first_footer.paragraph_format.space_after = Pt(0)
    add_page_number(first_footer)


def add_cited_paragraph(
    doc: Document,
    text: str,
    *,
    align=WD_ALIGN_PARAGRAPH.JUSTIFY,
    first_line_indent: float = 0.16,
    size=BODY_SIZE,
    space_after=Pt(3),
) -> None:
    paragraph = doc.add_paragraph()
    paragraph.alignment = align
    paragraph.paragraph_format.space_after = space_after
    paragraph.paragraph_format.line_spacing = 1.08
    if first_line_indent:
        paragraph.paragraph_format.first_line_indent = Inches(first_line_indent)

    parts = re.split(r"(\[\[CITE:.*?\]\])", text)
    for part in parts:
        if not part:
            continue
        match = re.fullmatch(r"\[\[CITE:(.*?)\]\]", part)
        if match:
            citation_run = paragraph.add_run(match.group(1))
            set_run_font(citation_run, size=size, color=CITE_BLUE)
        else:
            run = paragraph.add_run(part)
            set_run_font(run, size=size)


def add_heading(doc: Document, text: str, *, before=Pt(8), after=Pt(4)) -> None:
    paragraph = doc.add_paragraph()
    paragraph.alignment = WD_ALIGN_PARAGRAPH.LEFT
    paragraph.paragraph_format.space_before = before
    paragraph.paragraph_format.space_after = after
    paragraph.paragraph_format.keep_with_next = True
    run = paragraph.add_run(text)
    set_run_font(run, size=Pt(11.5), bold=True)


def add_reference_paragraph(doc: Document, text: str) -> None:
    paragraph = doc.add_paragraph()
    paragraph.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
    paragraph.paragraph_format.space_after = Pt(2)
    paragraph.paragraph_format.left_indent = Inches(0.22)
    paragraph.paragraph_format.first_line_indent = Inches(-0.22)
    paragraph.paragraph_format.line_spacing = 1.0
    run = paragraph.add_run(text)
    set_run_font(run, size=Pt(9.6))


def read_abstract_source() -> dict[str, str]:
    source = Document(str(ABSTRACT_PATH))
    items = [p.text.strip() for p in source.paragraphs if p.text.strip()]
    return {
        "institute": items[0],
        "program": items[1],
        "location": items[2],
        "studio": items[3],
        "title": items[4],
        "authors": items[5],
        "affiliation": items[6],
        "supervisor": items[7],
        "keywords": items[8].replace("Keywords: ", ""),
        "abstract_heading": items[9],
        "abstract": items[10],
    }


def add_title_block(doc: Document, abstract_data: dict[str, str]) -> None:
    if LOGO_PATH.exists():
        p = doc.add_paragraph()
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        run = p.add_run()
        run.add_picture(str(LOGO_PATH), width=Inches(0.95))

    for key in ("institute", "program", "location"):
        paragraph = doc.add_paragraph()
        paragraph.alignment = WD_ALIGN_PARAGRAPH.CENTER
        paragraph.paragraph_format.space_after = Pt(0)
        run = paragraph.add_run(abstract_data[key])
        set_run_font(run, size=SMALL_SIZE)

    title_tag = doc.add_paragraph()
    title_tag.alignment = WD_ALIGN_PARAGRAPH.CENTER
    title_tag.paragraph_format.space_before = Pt(4)
    title_tag.paragraph_format.space_after = Pt(2)
    run = title_tag.add_run(abstract_data["studio"])
    set_run_font(run, size=Pt(12), bold=True)

    title = doc.add_paragraph()
    title.alignment = WD_ALIGN_PARAGRAPH.CENTER
    title.paragraph_format.space_after = Pt(4)
    run = title.add_run(abstract_data["title"])
    set_run_font(run, size=Pt(16), bold=True)

    authors = doc.add_paragraph()
    authors.alignment = WD_ALIGN_PARAGRAPH.CENTER
    authors.paragraph_format.space_after = Pt(2)
    run = authors.add_run(abstract_data["authors"])
    set_run_font(run, size=Pt(11))

    affiliation = doc.add_paragraph()
    affiliation.alignment = WD_ALIGN_PARAGRAPH.CENTER
    affiliation.paragraph_format.space_after = Pt(1)
    run = affiliation.add_run(abstract_data["affiliation"])
    set_run_font(run, size=SMALL_SIZE, italic=True)

    supervisor = doc.add_paragraph()
    supervisor.alignment = WD_ALIGN_PARAGRAPH.CENTER
    supervisor.paragraph_format.space_after = Pt(6)
    run = supervisor.add_run(abstract_data["supervisor"])
    set_run_font(run, size=SMALL_SIZE)
    add_paragraph_border(supervisor)

    abstract_heading = doc.add_paragraph()
    abstract_heading.alignment = WD_ALIGN_PARAGRAPH.LEFT
    abstract_heading.paragraph_format.space_before = Pt(6)
    abstract_heading.paragraph_format.space_after = Pt(2)
    run = abstract_heading.add_run(abstract_data["abstract_heading"])
    set_run_font(run, size=Pt(11), bold=True)

    abstract_body = doc.add_paragraph()
    abstract_body.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
    abstract_body.paragraph_format.space_after = Pt(4)
    abstract_body.paragraph_format.line_spacing = 1.08
    run = abstract_body.add_run(abstract_data["abstract"])
    set_run_font(run, size=BODY_SIZE)

    keywords = doc.add_paragraph()
    keywords.alignment = WD_ALIGN_PARAGRAPH.LEFT
    keywords.paragraph_format.space_after = Pt(4)
    run = keywords.add_run("Keywords: ")
    set_run_font(run, size=SMALL_SIZE, bold=True)
    run = keywords.add_run(abstract_data["keywords"])
    set_run_font(run, size=SMALL_SIZE)
    add_paragraph_border(keywords)


def add_body_section(doc: Document) -> None:
    section = doc.add_section(WD_SECTION.CONTINUOUS)
    section.top_margin = Inches(0.7)
    section.bottom_margin = Inches(0.65)
    section.left_margin = Inches(0.72)
    section.right_margin = Inches(0.72)
    section.header_distance = Inches(0.28)
    section.footer_distance = Inches(0.28)
    set_section_columns(section, 2)


def build_report() -> None:
    abstract_data = read_abstract_source()
    if REPORT_PATH.exists():
        shutil.copy2(REPORT_PATH, BACKUP_PATH)

    doc = Document()
    configure_document(doc)
    configure_header_footer(doc)
    add_title_block(doc, abstract_data)
    add_body_section(doc)

    sections = [
        (
            "1. Introduction",
            [
                "Scan-to-BIM remains one of the central problems in digital construction because dense point-cloud capture does not automatically provide the semantic and object-level structure required for useful building information models. Raw indoor scans preserve geometry, but they also contain clutter, noise, occlusion, irregular sampling, and incomplete boundaries that make direct BIM reconstruction unreliable without additional interpretation stages [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019; Chen and Luo, 2026)]].",
                "The broader motivation of this project was to move from raw point-cloud scenes toward reviewable architectural understanding and downstream BIM-oriented handoff. The initial vision also included HVAC-aware modeling, but the team later refined the delivered scope toward the parts of the workflow that could be implemented and validated most defensibly within the project timeline: preprocessing, segmentation, semantic reasoning, operator review, and early IFC export [[CITE:(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Yue et al., 2024)]].",
                "The final result is therefore not a model-only experiment, but a hybrid framework named Scan to BIM Studio. Its core idea is to combine deterministic geometric processing with bounded semantic evidence from deep learning, so that the system benefits from modern segmentation research while still preserving traceability, fallback behavior, and reviewer-facing artifacts [[CITE:(Hu et al., 2020; Martens and Blankenbach, 2023; Zbirovsky and Nezerka, 2025)]].",
            ],
        ),
        (
            "2. Business Need and Research Motivation",
            [
                "In practice, point-cloud acquisition has become easier than point-cloud interpretation. Laser scanning and related capture technologies can produce highly detailed representations of existing buildings, yet many architecture, renovation, and facility workflows still depend on labor-intensive manual remodeling before the data becomes usable in BIM-centered processes [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019)]].",
                "That gap creates both an industry problem and a strong project opportunity. A workflow that can reduce the manual effort required to understand walls, floors, ceilings, windows, doors, and later service elements offers value for retrofit planning, documentation recovery, space understanding, and digital handoff across tools that expect structured building objects rather than unorganized point sets [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019; Zbirovsky and Nezerka, 2025)]].",
                "From a project-evaluation perspective, the importance of this work also lies in how it balances research depth and implementation realism. The team did not only build a pipeline; it studied the literature, compared competing strategies, refined scope when needed, and delivered a platform prototype that connects technical processing, operator review, and BIM-oriented export in one workflow [[CITE:(Yue et al., 2024; Chen and Luo, 2026)]].",
            ],
        ),
        (
            "3. Literature Context",
            [
                "The literature reviewed for this project consistently treats scan-to-BIM as a staged workflow rather than as a single prediction problem. Surveys on BIM for existing buildings and on construction point-cloud applications show that successful systems usually combine preprocessing, segmentation, semantic interpretation, contextual reasoning, and downstream model generation instead of depending on one isolated algorithm [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019; Yue et al., 2024; Chen and Luo, 2026)]].",
                "Deterministic geometric methods were especially influential in shaping the project. VOX2BIM+ and Cloud2BIM illustrate how rule-based or geometry-led automation can produce explainable indoor segmentation and IFC-oriented model generation, while AI-driven Manhattan-world pipelines show that stronger automation is possible when assumptions about structure remain explicit and well bounded [[CITE:(Martens and Blankenbach, 2023; Mehranfar, Braun and Borrmann, 2024; Zbirovsky and Nezerka, 2025)]].",
                "At the same time, deep-learning literature made clear that semantic enrichment is difficult to ignore. RandLA-Net demonstrated efficient large-scene semantic segmentation directly on point clouds, while Scan2BIM-Net and later BIMNet-oriented instance or voxel segmentation work showed the value of learned context for architectural categories that are hard to describe with simple rules alone [[CITE:(Hu et al., 2020; Perez-Perez, Golparvar-Fard and El-Rayes, 2021; Campagnolo et al., 2023; Yue et al., 2024)]].",
                "Two additional literature streams were important for the final design. First, HVAC and MEP reconstruction studies confirmed that service elements are substantially harder than basic architectural surfaces because they demand stronger fitting logic, richer priors, and more specialized validation data [[CITE:(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021)]]. Second, point-cloud storage and exchange studies helped justify the project's focus on transparent text-based formats such as `.xyz` and `.txt` in the active pipeline while keeping richer formats such as E57 in the broader interoperability roadmap [[CITE:(Khalsa, Pritchard and Veenendaal, 2022)]].",
            ],
        ),
        (
            "4. Project Evolution and Methodology",
            [
                "The project evolved through a literature-driven and branch-based engineering process rather than through one fixed implementation from the start. Early branches explored BIMNet-related segmentation paths, dense block processing, geometric rule classifiers, RandLA integration, window and opening refinements, and later IFC-oriented delivery, with each stage narrowing the solution toward what could be defended most convincingly in both code and documentation [[CITE:(Perez-Perez, Golparvar-Fard and El-Rayes, 2021; Campagnolo et al., 2023; Hu et al., 2020; Zbirovsky and Nezerka, 2025)]].",
                "Several technical directions were compared before the final architecture stabilized. Deterministic geometric pipelines were attractive because they preserved explainability and local control, while learned methods offered better semantic reach when geometry alone was insufficient. The final methodology therefore favored a deterministic-first pipeline that could accept learned predictions through controlled interfaces instead of making the whole system dependent on one model path [[CITE:(Martens and Blankenbach, 2023; Mehranfar, Braun and Borrmann, 2024; Hu et al., 2020; Noichl and Collins, 2024)]].",
                "Scope refinement was also part of the methodology, not a weakness outside it. The decision to reduce emphasis on HVAC delivery and prioritize architectural interpretation, studio interaction, and early IFC handoff came from repeated evidence gathered during implementation and literature review: the architectural lane could be made coherent, testable, and well documented, whereas the full HVAC lane required more domain-specific modeling and validation than the project could complete responsibly [[CITE:(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)]].",
            ],
        ),
        (
            "5. System Architecture",
            [
                "The final architecture is best understood as a layered platform built around a deterministic C# point-cloud engine, a command-line orchestration root, a lightweight API surface, a user-facing desktop studio, and a bounded Python machine-learning lane. This separation of responsibilities prevents experimental model code from destabilizing the geometric backbone and makes it possible to evolve the user-facing application without rewriting the core processing logic [[CITE:(Volk, Stengel and Schultmann, 2014; Hu et al., 2020; Chen and Luo, 2026)]].",
                "Within this architecture, `PointCloudEngine` owns the main data-processing stages, feature extraction logic, segmentation behavior, semantic reasoning, and artifact production. `PipelineRunner` composes those stages into a reproducible execution flow, while `PointCloudPipeline.Api` exposes job-style execution and artifact retrieval. This architectural layering is important because it turns the project into a platform prototype rather than a collection of disconnected scripts [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019)]].",
                "The final phase added a real application layer through a WPF/WebView2 desktop host and a React/TypeScript studio interface. That layer allows scan import, lightweight local preview, job submission, artifact review, and export-oriented interaction over the same backend pipeline. In other words, the project now includes an operator-facing surface and not only developer-oriented tooling [[CITE:(Yue et al., 2024; Zbirovsky and Nezerka, 2025)]].",
                "Architecturally, the project also makes deliberate data-format choices. ASCII-based `.xyz` and `.txt` files were prioritized because they are transparent, easy to parse locally, and suitable for iterative processing during development, while E57 remains recognized as a broader exchange path for future expansion. This keeps the active workflow practical without presenting its format handling as an invented convention outside point-cloud standards [[CITE:(Khalsa, Pritchard and Veenendaal, 2022)]].",
            ],
        ),
        (
            "6. Final Implemented Pipeline",
            [
                "The active runtime flow is the clearest statement of the project's delivered technical scope. It executes as a staged chain of point-cloud reading, density reduction, scan-quality preflight when classification is requested, normal estimation, optional DBSCAN-style cleanup, region-growing segmentation, PCA-based segment description, and semantic classification with learned evidence fused back at the segment level [[CITE:(Ruan and Liu, 2022; Szutor and Zichar, 2023; Hu et al., 2020; Chen and Luo, 2026)]].",
                "The ingestion stage establishes the internal point set from `.xyz` or `.txt` input and keeps the data path simple enough for transparent debugging and artifact inspection. After loading, density reduction reduces redundant spatial sampling and keeps later neighborhood and segmentation operations computationally manageable, which matches the practical trade-offs emphasized by recent indoor point-cloud pipelines [[CITE:(Khalsa, Pritchard and Veenendaal, 2022; Martens and Blankenbach, 2023; Zbirovsky and Nezerka, 2025)]].",
                "When semantic processing is requested, the pipeline then performs a preflight quality check before deeper interpretation proceeds. This quality-aware step is useful because later classification should only be trusted when the scan retains enough structure for segmentation and geometry-based inference. The project therefore treats trustworthiness as part of the pipeline and not as an afterthought applied after labels have already been produced [[CITE:(Volk, Stengel and Schultmann, 2014; Chen and Luo, 2026)]].",
                "Normal estimation and optional outlier filtering prepare the cloud for structurally meaningful segmentation. Local normals describe surface orientation, while configurable DBSCAN-style cleanup reduces isolated noise that would otherwise create false fragments and unstable neighborhoods. These are standard but important preparations because segmentation quality depends heavily on the reliability of local geometric evidence [[CITE:(Szutor and Zichar, 2023; Ruan and Liu, 2022)]].",
                "Region-growing segmentation then becomes the backbone of the semantic workflow. Instead of classifying points independently from the start, the project groups them into coherent geometric regions that can later be measured, compared, and reviewed more effectively. PCA descriptors derived from those segments provide extent, orientation, and shape summaries that feed the deterministic classification layer [[CITE:(Ruan and Liu, 2022; Martens and Blankenbach, 2023)]].",
                "This overall ordering was not chosen arbitrarily. It reflects the common lesson across scan-to-BIM research that semantic interpretation becomes more defensible when it is built on prepared geometry, explicit segments, and stable intermediate artifacts instead of treating raw point labels as sufficient end results [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019; Yue et al., 2024; Zbirovsky and Nezerka, 2025)]].",
            ],
        ),
        (
            "7. Classification Strategy and Semantic Reasoning",
            [
                "The classification layer is one of the project's strongest technical contributions because it translates geometric segments into reviewable semantic decisions instead of producing labels with little explanation. At its foundation is a deterministic classifier that reasons over PCA-derived descriptors, orientation, extent, relative position, and contextual relationships between neighboring segments [[CITE:(Ruan and Liu, 2022; Martens and Blankenbach, 2023)]].",
                "This rule-based path is not just a backup for model failure. It is an active semantic tier that can classify floors, ceilings, finish-surface-like regions, openings, clutter, and review-required cases while preserving the uncertainty of ambiguous segments rather than forcing overconfident assignments. That behavior proved especially valuable in scenes with fragmentary surfaces, occlusions, and mixed architectural evidence [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019)]].",
                "Learned semantic evidence enters through RandLA-Net, which is used as a scene-level deep learning model for semantic segmentation of large-scale point clouds. Its predictions are not consumed blindly; they are mapped back to the existing segment structure and evaluated through vote strength, coverage, confidence, and geometric consistency before they influence the final segment label [[CITE:(Hu et al., 2020; Yue et al., 2024)]].",
                "Earlier exploration of Scan2BIM-Net and BIMNet-oriented voxel or instance segmentation was still valuable even though those routes did not define the final branch. They helped the team understand how learned architectural context can improve semantic enrichment, but they also highlighted the cost of making the whole workflow depend on data-heavy or block-sensitive model paths under local project constraints [[CITE:(Perez-Perez, Golparvar-Fard and El-Rayes, 2021; Campagnolo et al., 2023; Noichl and Collins, 2024)]].",
                "The semantic layer also includes specialized reasoning for finish surfaces, windows, doors, and review-oriented cases. This matters because real indoor scenes rarely present ideal textbook walls and openings; they appear as partial fragments embedded in larger surfaces. The project therefore evolved toward cautious architectural interpretation rather than aggressive label promotion, which makes the final outputs more believable for both reviewers and downstream export [[CITE:(Dimitrov and Golparvar-Fard, 2015; Chen and Luo, 2026)]].",
            ],
        ),
        (
            "8. Implementation Highlights and Final-Phase Extensions",
            [
                "One of the clearest implementation strengths of the project is that the pipeline is formalized as a stage-oriented engine with reusable orchestration surfaces instead of being spread across ad hoc scripts. That structure made it possible to preserve configuration, stage boundaries, artifact outputs, and learned-model contracts while development moved through multiple technical branches [[CITE:(Volk, Stengel and Schultmann, 2014; Chen and Luo, 2026)]].",
                "The final phase also moved the work beyond backend processing by adding a real studio application. Through the desktop host and web-based UI, the project now supports scan preview, upload-oriented processing, status tracking, segmented artifact loading, semantic review, and export-oriented navigation. Some views still need refinement, but the presence of a working operator surface is a meaningful final-stage contribution [[CITE:(Yue et al., 2024; Zbirovsky and Nezerka, 2025)]].",
                "A second major extension in the final phase is BIM handoff. The current exporter writes `building.ifc` together with `bim_handoff.json`, which means the project now delivers a real exchange artifact path rather than stopping at semantic point clouds alone. The first supported IFC mapping is intentionally narrow and confidence-gated, focusing on selected architectural categories such as walls, slabs, ceilings, and columns instead of claiming complete BIM authoring maturity [[CITE:(Zbirovsky and Nezerka, 2025; Chen and Luo, 2026)]].",
                "This combination of pipeline engine, studio interface, and early IFC export is important for how the project should be evaluated. It shows that the final product is not only a segmentation prototype; it is a structured scan-to-BIM platform that already touches ingestion, interpretation, human review, and downstream handoff in one coherent environment [[CITE:(Volk, Stengel and Schultmann, 2014; Wang and Kim, 2019)]].",
            ],
        ),
        (
            "9. Validation and Results Discussion",
            [
                "Validation in this project was carried out through staged execution checks, smoke runs on representative scenes, artifact inspection, semantic plausibility review, and degraded-mode observation rather than through one narrow metric alone. This approach matched the actual nature of the delivered system, where correctness depends on how multiple processing stages align rather than on a single classifier output [[CITE:(Volk, Stengel and Schultmann, 2014; Chen and Luo, 2026)]].",
                "The strongest delivered results are found in the deterministic geometric backbone, the region-to-semantics reasoning workflow, the segment-level fusion of learned scene evidence, and the provenance-rich artifact trail. These results support a credible claim that the project delivers a coherent platform for architectural point-cloud interpretation instead of a disconnected sequence of isolated experiments [[CITE:(Ruan and Liu, 2022; Hu et al., 2020; Martens and Blankenbach, 2023)]].",
                "The final phase strengthened that claim further by adding a desktop studio and a working IFC handoff stage. Even though both layers still need refinement, they materially improve the project's completeness because they connect processing results to a user-facing workflow and to a recognizable BIM exchange artifact, which is closer to real scan-to-BIM practice than stopping at colored point labels [[CITE:(Zbirovsky and Nezerka, 2025; Yue et al., 2024)]].",
                "At the same time, the results must be interpreted honestly. The most mature achievements are architectural preprocessing, segmentation, semantic classification, interface-supported review, and initial BIM export, not fully automatic industrial BIM authoring across all categories. Presenting the project in that balanced way actually strengthens its credibility rather than weakening it [[CITE:(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021; Chen and Luo, 2026)]].",
            ],
        ),
        (
            "10. Limitations and Future Work",
            [
                "The most important limitation is scope. Although the broader vision included HVAC and MEP reconstruction together with richer BIM authoring, the final implementation is most reliable in architectural interpretation. HVAC-related reasoning remains visible in the research journey and in some classification vocabulary, but it should not be presented as a completed production subsystem in the current branch [[CITE:(Dimitrov and Golparvar-Fard, 2015; Wang et al., 2021)]].",
                "Validation breadth is another limitation. The pipeline was exercised carefully through repeated runs and artifact inspection, yet it has not been benchmarked across the larger and more diverse dataset portfolio that would be required for strong industrial generalization claims. This is especially relevant for scenes with heavy clutter, unusual layouts, or service-dense environments [[CITE:(Yue et al., 2024; Chen and Luo, 2026)]].",
                "The IFC path is real but still early. Current exports rely on simplified geometric approximations and category-gated mapping, so future work should focus on richer geometry recovery, broader semantic coverage, stronger downstream import validation, and tighter compatibility with BIM authoring tools and Revit-oriented workflows [[CITE:(Zbirovsky and Nezerka, 2025; Chen and Luo, 2026)]].",
                "Future research should also deepen the learned semantic lane without abandoning the project's core principle of controlled integration. That includes broader comparison among RandLA-Net and data-efficient alternatives, stronger synthetic-data or weak-supervision strategies for scarce domains, and a more complete return to HVAC/MEP modeling once adequate validation data and fitting logic are available [[CITE:(Hu et al., 2020; Noichl and Collins, 2024; Yue et al., 2024)]].",
            ],
        ),
        (
            "11. Conclusion",
            [
                "Scan to BIM Studio is best understood as a research-driven hybrid framework for indoor architectural point-cloud segmentation, semantic interpretation, operator review, and early BIM handoff. Its main contribution is not a claim of perfect end-to-end automation, but a defensible platform prototype that connects deterministic geometry, bounded deep-learning evidence, interface-supported review, and IFC-oriented export within one traceable workflow [[CITE:(Volk, Stengel and Schultmann, 2014; Hu et al., 2020; Zbirovsky and Nezerka, 2025)]].",
                "What makes the project stand out is the documented process behind it: broad literature review, comparison of geometric and learned methods, responsible scope refinement, branch-based experimentation, and a final implementation that remains honest about its boundaries while still delivering substantial technical work. That combination gives the project both academic value and practical relevance as a foundation for future scan-to-BIM development [[CITE:(Wang and Kim, 2019; Yue et al., 2024; Chen and Luo, 2026)]].",
            ],
        ),
    ]

    references = [
        "Campagnolo, D., Camuffo, E., Michieli, U., Borin, P., Milani, S. and Giordano, A. (2023) 'Fully automated scan-to-BIM via point cloud instance segmentation', in IEEE International Conference on Image Processing (ICIP 2023), pp. 291-295. doi: 10.1109/ICIP49359.2023.10222064.",
        "Chen, Y. and Luo, X. (2026) Indoor scan-to-BIM workflows: Progress, challenges, and future directions. Automation in Construction.",
        "Dimitrov, A. and Golparvar-Fard, M. (2015) 'Segmentation of building point cloud models including detailed architectural/structural features and MEP systems', Automation in Construction, 51, pp. 32-45. doi: 10.1016/j.autcon.2014.12.015.",
        "Hu, Q., Yang, B., Xie, L., Rosa, S., Guo, Y., Wang, Z., Trigoni, N. and Markham, A. (2020) 'RandLA-Net: Efficient semantic segmentation of large-scale point clouds', Proceedings of the IEEE/CVF Conference on Computer Vision and Pattern Recognition (CVPR), pp. 11108-11117.",
        "Khalsa, S.J.S., Pritchard, C.J. and Veenendaal, B. (2022) A Review of Options for Storage and Access of Point Cloud Data in the Cloud.",
        "Martens, J. and Blankenbach, J. (2023) 'VOX2BIM+ - A fast and robust approach for automated indoor point cloud segmentation and building model generation', PFG - Journal of Photogrammetry, Remote Sensing and Geoinformation Science, 91(4), pp. 273-294. doi: 10.1007/s41064-023-00243-1.",
        "Mehranfar, M., Braun, A. and Borrmann, A. (2024) 'From dense point clouds to semantic digital models: End-to-end AI-based automation procedure for Manhattan-world structures', Automation in Construction, 162, 105392. doi: 10.1016/j.autcon.2024.105392.",
        "Noichl, F. and Collins, F.C. (2024) 'Enhancing point cloud semantic segmentation in the data-scarce domain of industrial plants through synthetic data', Computer-Aided Civil and Infrastructure Engineering.",
        "Perez-Perez, Y., Golparvar-Fard, M. and El-Rayes, K. (2021) 'Scan2BIM-Net: Deep learning method for segmentation of point clouds for scan-to-BIM', Journal of Construction Engineering and Management, 147(9), 04021107. doi: 10.1061/(ASCE)CO.1943-7862.0002132.",
        "Ruan, M. and Liu, Q. (2022) 'Automatic region-growing system for the segmentation of large point clouds', Automation in Construction, 138, 104250. doi: 10.1016/j.autcon.2022.104250.",
        "Szutor, P. and Zichar, M. (2023) 'Fast radius outlier filter variant for large point clouds', Data, 8(10), 149. doi: 10.3390/data8100149.",
        "Volk, R., Stengel, J. and Schultmann, F. (2014) 'Building Information Modeling (BIM) for existing buildings - Literature review and future needs', Automation in Construction, 38, pp. 109-127.",
        "Wang, B., Yin, C., Luo, H., Cheng, J.C.P. and Wang, Q. (2021) 'Fully automated generation of parametric BIM for MEP scenes based on terrestrial laser scanning data', Automation in Construction, 125, 103615. doi: 10.1016/j.autcon.2021.103615.",
        "Wang, Q. and Kim, M.K. (2019) 'Applications of 3D point cloud data in the construction industry: A fifteen-year review from 2004 to 2018', Advanced Engineering Informatics, 39, pp. 306-319. doi: 10.1016/j.aei.2019.02.007.",
        "Yue, H., Wang, Q., Zhao, H., Zeng, N. and Tan, Y. (2024) 'Deep learning applications for point clouds in the construction industry', Automation in Construction, 168, 105769. doi: 10.1016/j.autcon.2024.105769.",
        "Zbirovsky, S. and Nezerka, V. (2025) 'Cloud2BIM: An open-source automatic pipeline for efficient conversion of large-scale point clouds into IFC format', Automation in Construction, 177, 106303. doi: 10.1016/j.autcon.2025.106303.",
    ]

    for heading, paragraphs in sections:
        add_heading(doc, heading)
        for paragraph in paragraphs:
            add_cited_paragraph(doc, paragraph)

    add_heading(doc, "References", before=Pt(10), after=Pt(4))
    for reference in references:
        add_reference_paragraph(doc, reference)

    doc.save(str(REPORT_PATH))


if __name__ == "__main__":
    build_report()
