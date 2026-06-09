import {
  ArrowRight,
  Box,
  Check,
  ChevronDown,
  Download,
  FileInput,
  Layers3,
  PlugZap,
  RotateCcw,
  ScanLine,
  TriangleAlert,
  Upload,
  Wand2,
} from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { PointCloudViewer, type SegmentSelection } from '../components/PointCloudViewer.tsx'
import { StudioShell } from '../components/StudioShell.tsx'
import type { RoomScan, ViewerMode, XyzPointCloud } from '../domain/models.ts'
import { xyzPreviewLimit } from '../pointcloud/xyzParser.ts'
import { useStudioState } from '../state/StudioState.tsx'
import {
  roomLabel,
  useBridgeViewModel,
  useExportViewModel,
  useImportViewModel,
  useInspectorViewModel,
  useMappingViewModel,
  useProcessingViewModel,
  useReviewViewModel,
  useViewerViewModel,
} from '../viewModels/studioViewModels.ts'

function ViewInspector({
  room,
  mode,
  cloud,
}: {
  room: RoomScan | undefined
  mode: ViewerMode
  cloud: XyzPointCloud | null
}) {
  const { artifacts, integrationSummary, preflightDiagnostic, revitPreview } =
    useInspectorViewModel(room?.id ?? 'hallway-1')

  return (
    <div className="inspector">
      <p className="panel-label">INSPECTOR</p>
      <h2>{roomLabel(room)}</h2>
      <dl className="property-list">
        <div>
          <dt>View</dt>
          <dd>{mode.toUpperCase()}</dd>
        </div>
        <div>
          <dt>Source</dt>
          <dd>{cloud?.name ?? room?.source ?? '--'}</dd>
        </div>
        <div>
          <dt>Points</dt>
          <dd>{cloud?.originalCount.toLocaleString() ?? '--'}</dd>
        </div>
        <div>
          <dt>Rendered</dt>
          <dd>{cloud?.renderedCount.toLocaleString() ?? '--'}</dd>
        </div>
        <div>
          <dt>Confidence</dt>
          <dd>{room?.confidence ? `${Math.round(room.confidence * 100)}%` : '--'}</dd>
        </div>
      </dl>
      <p className="panel-label section-gap">ARTIFACTS</p>
      <div className="artifact-list">
        {artifacts.map((artifact) => (
          <div key={artifact.id}>
            <span>{artifact.kind}</span>
            <small className={artifact.state}>{artifact.state}</small>
          </div>
        ))}
      </div>
      {mode === 'classified' && integrationSummary && (
        <>
          <p className="panel-label section-gap">INTEGRATION</p>
          <dl className="property-list">
            <div>
              <dt>Segments</dt>
              <dd>{integrationSummary.totalSegments.toLocaleString()}</dd>
            </div>
            <div>
              <dt>Model Priority</dt>
              <dd>{Object.values(integrationSummary.acceptedModelPriorityCounts).reduce((sum, value) => sum + value, 0)}</dd>
            </div>
            <div>
              <dt>Beam Model</dt>
              <dd>{integrationSummary.beamEvidence.acceptedModelPriority}</dd>
            </div>
            <div>
              <dt>Beam Review</dt>
              <dd>{integrationSummary.beamEvidence.geometryOnlyReview + integrationSummary.beamEvidence.belowThreshold}</dd>
            </div>
          </dl>
        </>
      )}
      {preflightDiagnostic && (
        <>
          <p className="panel-label section-gap">PREFLIGHT</p>
          <dl className="property-list">
            <div>
              <dt>Density P10</dt>
              <dd>{preflightDiagnostic.pdPtsPerM3P10?.toLocaleString() ?? '--'}</dd>
            </div>
            <div>
              <dt>Density Gate</dt>
              <dd>{preflightDiagnostic.pdP10AboveThreshold === null ? '--' : preflightDiagnostic.pdP10AboveThreshold ? 'PASS' : 'FAIL'}</dd>
            </div>
            <div>
              <dt>DOC P10</dt>
              <dd>{preflightDiagnostic.docP10 ?? '--'}</dd>
            </div>
            <div>
              <dt>DOC Gate</dt>
              <dd>{preflightDiagnostic.docP10AboveThreshold === null ? '--' : preflightDiagnostic.docP10AboveThreshold ? 'PASS' : 'FAIL'}</dd>
            </div>
          </dl>
        </>
      )}
      {revitPreview && (
        <>
          <p className="panel-label section-gap">REVIT EXECUTION PREVIEW</p>
          <dl className="property-list">
            <div><dt>Walls / Floors / Ceilings</dt><dd>{revitPreview.walls} / {revitPreview.floors} / {revitPreview.ceilings}</dd></div>
            <div><dt>Doors / Windows</dt><dd>{revitPreview.doors} / {revitPreview.windows}</dd></div>
            <div><dt>Columns / Beams</dt><dd>{revitPreview.columns} / {revitPreview.beams}</dd></div>
            <div><dt>Family Types</dt><dd>{revitPreview.duplicatedFamilyTypes}</dd></div>
            <div><dt>Fallback Openings</dt><dd>{revitPreview.fallbackOpenings}</dd></div>
            <div><dt>Pending Approvals</dt><dd>{revitPreview.pendingApprovals}</dd></div>
            <div><dt>Review Only</dt><dd>{revitPreview.reviewOnly}</dd></div>
            <div><dt>Coordinates</dt><dd>{revitPreview.coordinateStatus}</dd></div>
          </dl>
        </>
      )}
      <p className="format-note">
        Preview reads local XYZ only and displays up to {xyzPreviewLimit.toLocaleString()} points.
        E57 and LAS/LAZ stay available after backend adapters are connected.
      </p>
    </div>
  )
}

function ViewTabs({ roomId, mode }: { roomId: string; mode: ViewerMode }) {
  return (
    <nav className="view-tabs">
      <Link className={mode === 'raw' ? 'selected' : ''} to={`/viewer/raw/${roomId}`}>
        Raw Room Preview
      </Link>
      <Link className={mode === 'segmented' ? 'selected' : ''} to={`/viewer/segmented/${roomId}`}>
        Segmented Elements
      </Link>
      <Link className={mode === 'classified' ? 'selected' : ''} to={`/viewer/classified/${roomId}`}>
        Classified Elements
      </Link>
    </nav>
  )
}

export function ViewerPage({ mode, workspace = false }: { mode: ViewerMode; workspace?: boolean }) {
  const viewModel = useViewerViewModel(mode, workspace)
  const { roomId, room, cloud, loading, error, acceptUpload, dropFile, startProcess } = viewModel

  return (
    <StudioShell
      title={viewModel.title}
      subtitle={viewModel.subtitle}
      activeRoomId={roomId}
      inspector={<ViewInspector room={room} mode={mode} cloud={cloud} />}
    >
      <header className="screen-heading">
        <div>
          <p className="eyebrow">{viewModel.headingEyebrow}</p>
          <h1>{viewModel.headingTitle}</h1>
        </div>
        <div className="heading-actions">
          {mode === 'raw' && (
            <label className="secondary-action">
              <Upload size={14} /> Load XYZ / TXT
              <input
                hidden
                type="file"
                accept=".xyz,.txt"
                onChange={(event) => acceptUpload(event.target.files?.[0])}
              />
            </label>
          )}
          {mode === 'raw' && (
            <button className="primary-action" type="button" onClick={startProcess}>
              <Wand2 size={14} /> Process Point Cloud
            </button>
          )}
        </div>
      </header>
      <ViewTabs roomId={roomId} mode={mode} />
      <div
        className={mode === 'raw' ? 'viewer-wrap can-drop' : 'viewer-wrap'}
        onDragOver={(event) => event.preventDefault()}
        onDrop={mode === 'raw' ? dropFile : undefined}
      >
        <PointCloudViewer cloud={cloud} mode={mode} loading={loading} colorLegend={viewModel.colorLegend} />
        {mode === 'raw' && <span className="drop-hint">DROP LOCAL .XYZ / .TXT TO REPLACE RAW PREVIEW</span>}
        {error && <p className="inline-error">{error}</p>}
      </div>
    </StudioShell>
  )
}

export function ImportPage() {
  const { folders, folderId, setFolderId, fileName, acceptFile, dropFile, previewRawScan, previewDisabled } =
    useImportViewModel()
  const { aiPlannerStatus } = useStudioState()

  return (
    <StudioShell
      title="Import Scan"
      subtitle="ADD LOCAL SOURCE DATA"
      inspector={
        <div className="inspector">
          <p className="panel-label">IMPORT SETTINGS</p>
          <label className="field">
            Assign to folder
            <select value={folderId} onChange={(event) => setFolderId(event.target.value)}>
              {folders.map((folder) => (
                <option value={folder.id} key={folder.id}>
                  {folder.name}
                </option>
              ))}
            </select>
          </label>
          <label className="field">
            Coordinate system
            <select defaultValue="local">
              <option value="local">Local survey origin</option>
            </select>
          </label>
          <label className="checkbox">
            <input defaultChecked type="checkbox" /> Preserve input coordinates
          </label>
          <p className="format-note">
            Local XYZ / TXT preview starts immediately. Backend upload occurs when processing starts and the API
            is reachable.
          </p>
          {aiPlannerStatus !== 'ready' && (
            <section className="ai-unavailable-warning" aria-label="AI planner unavailable">
              <TriangleAlert size={15} />
              <div>
                <strong>AI planner unavailable</strong>
                <span>
                  Chat input is disabled for now. Processing can continue with deterministic review-only fallback.
                </span>
              </div>
            </section>
          )}
        </div>
      }
    >
      <header className="screen-heading">
        <div>
          <p className="eyebrow">INPUT STAGE</p>
          <h1>Import Scan</h1>
        </div>
      </header>
      <section className="import-panel" onDragOver={(event) => event.preventDefault()} onDrop={dropFile}>
        <Upload size={32} />
        <h2>Drop point cloud source</h2>
        <p>XYZ / TXT preview is active in this standalone build.</p>
        <label className="primary-action">
          <FileInput size={14} /> Browse XYZ / TXT
          <input hidden type="file" accept=".xyz,.txt" onChange={(event) => acceptFile(event.target.files?.[0])} />
        </label>
        <div className="format-row">
          <strong>XYZ</strong>
          <strong>TXT</strong>
          <span>E57 / backend pending</span>
          <span>LAS / LAZ / backend pending</span>
        </div>
      </section>
      <section className="source-summary">
        <p className="panel-label">FILE SUMMARY</p>
        <div>
          <span>{fileName || 'Select an XYZ / TXT source'}</span>
          <span>{fileName ? 'Ready for local preview' : '12,000 points / demo asset'}</span>
          <button
            className="primary-action"
            type="button"
            onClick={previewRawScan}
            disabled={previewDisabled}
          >
            Preview Raw Scan <ArrowRight size={14} />
          </button>
        </div>
      </section>
    </StudioShell>
  )
}

export function ProcessingPage() {
  const { roomId, room, cloud, loading, progress, stage, complete, completeDisabled } =
    useProcessingViewModel()
  const { aiPlannerStatus } = useStudioState()

  return (
    <StudioShell
      title="Processing Point Cloud"
      subtitle={`${roomLabel(room)} / DEMO JOB`}
      activeRoomId={roomId}
      inspector={<ViewInspector room={room} mode="raw" cloud={cloud} />}
    >
      <div className="processing-underlay">
        <PointCloudViewer cloud={cloud} mode="raw" loading={loading} />
        <section className="processing-modal">
          <div className="spinner" />
          <p className="eyebrow">PROCESSING POINT CLOUD</p>
          <h1>{roomLabel(room)}</h1>
          <div className="progress-label">
            <span>{stage}</span>
            <strong>{progress}%</strong>
          </div>
          <progress value={progress} max={100} />
          <ul className="stage-list">
            <li className="done">
              <Check size={13} /> Filtering and normals
            </li>
            <li className="done">
              <Check size={13} /> Region growing segmentation
            </li>
            <li className="running">
              <RotateCcw size={13} /> Classification and artifact packaging
            </li>
          </ul>
          {aiPlannerStatus !== 'ready' && (
            <section className="ai-unavailable-warning compact" aria-label="AI fallback processing">
              <TriangleAlert size={14} />
              <span>AI chat unavailable; deterministic fallback processing remains enabled.</span>
            </section>
          )}
          <button className="primary-action" type="button" onClick={complete} disabled={completeDisabled}>
            Open Segmented Preview
          </button>
        </section>
      </div>
    </StudioShell>
  )
}

export function ReviewPage() {
  const {
    roomId,
    room,
    cloud,
    loading,
    colorLegend,
    reviewItems,
    reviewThreshold,
    confirmSelected,
    recordManualClassification,
  } = useReviewViewModel()
  const [focusedSegmentIndex, setFocusedSegmentIndex] = useState<number | null>(null)
  const [manualMenu, setManualMenu] = useState<SegmentSelection | null>(null)
  const [manualLabels, setManualLabels] = useState<Record<number, string>>({})
  const reviewLabelOptions = ['Wall', 'Floor', 'Ceiling', 'Column', 'Door', 'Window', 'HvacCandidate', 'ReviewRequired']

  const openManualMenu = (selection: SegmentSelection) => {
    setFocusedSegmentIndex(selection.segmentIndex)
    setManualMenu(selection)
  }

  const classifySegment = (segmentIndex: number, label: string) => {
    if (!label) {
      return
    }

    setManualLabels((current) => ({ ...current, [segmentIndex]: label }))
    setManualMenu(null)
    recordManualClassification(segmentIndex, label)
  }

  return (
    <StudioShell
      title="Review BIM"
      subtitle="CONFIDENCE AND ISSUES"
      activeRoomId={roomId}
      inspector={<ViewInspector room={room} mode="classified" cloud={cloud} />}
    >
      <header className="screen-heading">
        <div>
          <p className="eyebrow">QUALITY REVIEW</p>
          <h1>Review BIM Candidates</h1>
        </div>
        <button className="primary-action" type="button" onClick={confirmSelected}>
          Confirm Selected
        </button>
      </header>
      <div className="review-layout">
        <div className="review-preview-panel">
          <PointCloudViewer
            cloud={cloud}
            mode="classified"
            loading={loading}
            colorLegend={colorLegend}
            focusSegmentIndex={focusedSegmentIndex}
            onSegmentSelect={openManualMenu}
          />
          {manualMenu && (
            <div
              className="manual-classify-menu"
              style={{ left: manualMenu.clientX, top: manualMenu.clientY }}
            >
              <label>
                Segment {manualMenu.segmentIndex}
                <select
                  autoFocus
                  defaultValue=""
                  onChange={(event) => classifySegment(manualMenu.segmentIndex, event.target.value)}
                >
                  <option value="" disabled>Classify as...</option>
                  {reviewLabelOptions.map((label) => (
                    <option value={label} key={label}>{label}</option>
                  ))}
                </select>
              </label>
              <button type="button" onClick={() => setManualMenu(null)}>Cancel</button>
            </div>
          )}
        </div>
        <div className="review-preview-resize-handle" aria-hidden="true"><span /></div>
        <section className="issue-table">
          <header>
            <span>
              <TriangleAlert size={14} /> REVIEW REQUIRED / {reviewItems.length} ITEMS
            </span>
            <small>Low confidence threshold: {Math.round(reviewThreshold * 100)}%</small>
          </header>
          <div className="review-batch-toolbar">
            <span>0 selected</span>
            <select defaultValue="">
              <option value="" disabled>Batch classify as...</option>
              {reviewLabelOptions.map((label) => (
                <option value={label} key={label}>{label}</option>
              ))}
            </select>
            <button type="button" disabled>Resolve Selected</button>
            <button type="button" disabled>Undo Last</button>
          </div>
          {reviewItems.length === 0 && (
            <p className="issue-empty">No review-required or low-confidence segments found for this scan.</p>
          )}
          {reviewItems.map((item) => (
            <div
              className={focusedSegmentIndex === item.segmentIndex ? 'issue-row focused' : 'issue-row'}
              key={`${item.segmentIndex}-${item.reviewKind}`}
              onClick={() => setFocusedSegmentIndex(item.segmentIndex)}
            >
              <input type="checkbox" aria-label={`Select segment ${item.segmentIndex}`} />
              <strong>{manualLabels[item.segmentIndex] ?? item.element}</strong>
              <span>{item.reason}</span>
              <small>{item.confidence === null ? '--' : `${Math.round(item.confidence * 100)}%`}</small>
              <select
                value={manualLabels[item.segmentIndex] ?? ''}
                onChange={(event) => classifySegment(item.segmentIndex, event.target.value)}
              >
                <option value="" disabled>Classify as...</option>
                {reviewLabelOptions.map((label) => (
                  <option value={label} key={label}>{label}</option>
                ))}
              </select>
              <button type="button" disabled={!manualLabels[item.segmentIndex]}>Resolve</button>
            </div>
          ))}
        </section>
      </div>
    </StudioShell>
  )
}

export function MappingPage() {
  const { mappings, savePreset } = useMappingViewModel()

  return (
    <StudioShell title="BIM Mapping" subtitle="SEMANTIC TO AUTHORING CATEGORY">
      <header className="screen-heading">
        <div>
          <p className="eyebrow">MAPPING</p>
          <h1>Element Classification Mapping</h1>
        </div>
        <button className="secondary-action" type="button" onClick={savePreset}>
          Save Preset
        </button>
      </header>
      <section className="mapping-table">
        <header>
          <span>CLASS LABEL</span>
          <span>REVIT CATEGORY</span>
          <span>IFC ENTITY</span>
          <span>MIN CONF.</span>
          <span>STATUS</span>
        </header>
        {mappings.map((mapping) => (
          <div key={mapping.label}>
            <strong>{mapping.label}</strong>
            <span>{mapping.revitCategory}</span>
            <span>{mapping.ifcEntity}</span>
            <span>{Math.round(mapping.confidence * 100)}%</span>
            <small className={mapping.status}>{mapping.status}</small>
          </div>
        ))}
      </section>
    </StudioShell>
  )
}

export function ExportPage() {
  const {
    readiness,
    prepared,
    exporting,
    ifcAvailable,
    exportRoomName,
    handoffAvailable,
    prepare,
  } = useExportViewModel()

  return (
    <StudioShell title="Export Package" subtitle="BIM HANDOFF / LOCAL DEMO">
      <header className="screen-heading">
        <div>
          <p className="eyebrow">EXPORT</p>
          <h1>Prepare BIM Handoff</h1>
        </div>
      </header>
      <div className="export-grid">
        <section className="export-options">
          <h2>Output Settings</h2>
          <label className="field">
            Output format
            <select defaultValue="IFC4">
              <option>IFC4</option>
            </select>
          </label>
          <label className="checkbox">
            <input defaultChecked type="checkbox" /> Include local-to-project transform
          </label>
          <label className="checkbox">
            <input defaultChecked type="checkbox" /> Final elements only
          </label>
          <label className="field">
            Minimum confidence
            <input readOnly value={readiness ? readiness.finalConfidenceThreshold : 0.85} />
          </label>
          <button
            className="primary-action"
            type="button"
            onClick={() => void prepare()}
            disabled={!ifcAvailable || exporting}
          >
            <Download size={14} /> {exporting ? 'Downloading IFC' : 'Download IFC'}
          </button>
        </section>
        <section className="readiness">
          <p className="panel-label">EXPORT READINESS</p>
          <div className="ready-row">
            <Check size={15} /> Coordinates validated
          </div>
          <div className="warning-row">
            <TriangleAlert size={15} /> {readiness?.issueCount ?? 3} review issues remain
          </div>
          <div className={prepared ? 'package ready-package' : 'package'}>
            <Box size={26} />
            <strong>building.ifc</strong>
            <span>
              {prepared
                ? `Downloaded from ${exportRoomName}`
                : ifcAvailable
                  ? `${exportRoomName} IFC artifact is ready`
                  : 'Pending backend IFC artifact publication'}
            </span>
          </div>
          <div className={handoffAvailable ? 'package ready-package' : 'package'}>
            <Box size={26} />
            <strong>bim_handoff.json</strong>
            <span>{handoffAvailable ? 'Backend handoff metadata available' : 'Waiting for processed room metadata'}</span>
          </div>
        </section>
      </div>
    </StudioShell>
  )
}

export function BridgePage() {
  const { connected, toggle } = useBridgeViewModel()

  return (
    <div className="bridge-page">
      <header className="bridge-header">
        <div>
          <PlugZap size={18} />
          <strong>SCAN-TO-BIM BRIDGE</strong>
          <small>REVIT PANEL MOCK</small>
        </div>
        <Link to="/workspace">Open Studio Workspace</Link>
      </header>
      <div className="bridge-body">
        <aside className="bridge-toolrail">
          <ScanLine size={19} />
          <Layers3 size={19} />
          <Box size={19} />
        </aside>
        <main className="bridge-canvas">
          <p className="eyebrow">REVIT ACTIVE VIEW / LEVEL 01</p>
          <div className="model-wireframe">
            <div />
            <div />
            <div />
            <div />
          </div>
        </main>
        <aside className="bridge-dock">
          <p className="panel-label">SCAN-TO-BIM BRIDGE</p>
          <h1>Import BIM Package</h1>
          <div className="bridge-status">
            <span className={connected ? 'status-dot processed' : 'status-dot review'} />
            {connected ? 'Mock package loaded' : 'No package connected'}
          </div>
          <label className="field">
            Handoff package
            <div className="dock-input">north-tower_level-01_handoff.json</div>
          </label>
          <button className="secondary-action" type="button" onClick={toggle}>
            Load Mock Package
          </button>
          <section className="bridge-elements">
            <header>
              Proposed elements <ChevronDown size={14} />
            </header>
            <div>Walls <strong>24</strong></div>
            <div>Floors <strong>4</strong></div>
            <div>Review Required <strong>3</strong></div>
          </section>
          <button className="primary-action" type="button" onClick={toggle}>
            Create Revit Elements
          </button>
          <p className="format-note">
            Visual mock only. This is not a compiled Revit add-in and creates no document elements.
          </p>
        </aside>
      </div>
    </div>
  )
}
