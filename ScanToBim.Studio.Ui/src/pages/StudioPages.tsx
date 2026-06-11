import {
  ArrowRight,
  Check,
  FileInput,
  RotateCcw,
  TriangleAlert,
  Upload,
} from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { AIChatPanel } from '../components/AIChatPanel.tsx'
import { addHostNotificationListener, drawActionPlan } from '../bridge/revitHostBridge.ts'
import { PointCloudViewer, type SegmentSelection } from '../components/PointCloudViewer.tsx'
import { StudioShell } from '../components/StudioShell.tsx'
import type { HostNotification, RevitReviewDecision, RoomScan, ViewerMode, XyzPointCloud } from '../domain/models.ts'
import {
  roomLabel,
  useImportViewModel,
  useInspectorViewModel,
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
  const { artifacts, integrationSummary, revitPreview } =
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
    </div>
  )
}

function ViewTabs({ roomId, mode }: { roomId: string; mode: ViewerMode }) {
  return (
    <nav className="view-tabs">
      <Link className={mode === 'raw' ? 'selected' : ''} to={`/viewer/raw/${roomId}`}>
        Raw Room Preview
      </Link>
      <Link
        className={mode === 'segmented' ? 'selected' : ''}
        to={`/viewer/segmented/${roomId}`}
        data-tour="segmented-tab"
      >
        Segmented Elements
      </Link>
      <Link
        className={mode === 'classified' ? 'selected' : ''}
        to={`/viewer/classified/${roomId}`}
        data-tour="classified-tab"
      >
        Classified Elements
      </Link>
    </nav>
  )
}

export function ViewerPage({ mode, workspace = false }: { mode: ViewerMode; workspace?: boolean }) {
  const viewModel = useViewerViewModel(mode, workspace)
  const { roomId, room, cloud, loading, error, dropFile, startProcess } = viewModel

  return (
    <StudioShell
      title={viewModel.title}
      subtitle={viewModel.subtitle}
      activeRoomId={roomId}
      inspector={workspace ? <AIChatPanel roomId={roomId} onProcess={startProcess} /> : <ViewInspector room={room} mode={mode} cloud={cloud} />}
    >
      <header className="screen-heading" data-tour={mode === 'segmented' ? 'segmented-preview-heading' : undefined}>
        <div>
          <p className="eyebrow">{viewModel.headingEyebrow}</p>
          <h1>{viewModel.headingTitle}</h1>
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
  const {
    folders,
    folderId,
    setFolderId,
    fileName,
    selectedFormat,
    setSelectedFormat,
    importedFormat,
    fileAccept,
    acceptFile,
    dropFile,
    previewRawScan,
    previewDisabled,
  } =
    useImportViewModel()

  return (
    <StudioShell
      title="Import Scan"
      subtitle="ADD LOCAL SOURCE DATA"
      inspector={
        <div className="inspector">
          <p className="panel-label">IMPORT SETTINGS</p>
          <label className="field">
            Assign to folder
            <select value={folderId} onChange={(event) => setFolderId(event.target.value)} data-tour="folder-select">
              {folders.map((folder) => (
                <option value={folder.id} key={folder.id}>
                  {folder.name}
                </option>
              ))}
            </select>
          </label>
        </div>
      }
    >
      <header className="screen-heading">
        <div>
          <p className="eyebrow">INPUT STAGE</p>
          <h1>Import Scan</h1>
        </div>
      </header>
      <section
        className="import-panel"
        data-tour="import-dropzone"
        onDragOver={(event) => event.preventDefault()}
        onDrop={dropFile}
      >
        <Upload size={32} />
        <h2>Drop point cloud source</h2>
        <p>
          XYZ and TXT can be previewed locally. E57 is available as an industry-standard input and routes to backend
          processing.
        </p>
        <label className="field">
          Source format
          <select value={selectedFormat} onChange={(event) => setSelectedFormat(event.target.value as 'auto' | 'xyz' | 'txt' | 'e57')}>
            <option value="auto">Auto detect</option>
            <option value="xyz">XYZ</option>
            <option value="txt">TXT</option>
            <option value="e57">E57</option>
          </select>
        </label>
        <label className="primary-action">
          <FileInput size={14} /> Browse Scan Source
          <input hidden type="file" accept={fileAccept} onChange={(event) => acceptFile(event.target.files?.[0])} />
        </label>
        <div className="format-row">
          <strong>XYZ</strong>
          <strong>TXT</strong>
          <strong>E57</strong>
          <span>LAS / LAZ / backend pending</span>
        </div>
      </section>
      <section className="source-summary">
        <p className="panel-label">FILE SUMMARY</p>
        <div>
          <span>{fileName || 'Select an XYZ, TXT, or E57 source'}</span>
          <span>
            {fileName
              ? importedFormat === 'e57'
                ? 'Ready for backend processing'
                : 'Ready for local preview'
              : '12,000 points / demo asset'}
          </span>
          <button
            className="primary-action"
            type="button"
            onClick={previewRawScan}
            disabled={previewDisabled}
            data-tour="preview-raw"
          >
            {importedFormat === 'e57' ? 'Start Backend Processing' : 'Preview Raw Scan'} <ArrowRight size={14} />
          </button>
        </div>
      </section>
    </StudioShell>
  )
}

export function ProcessingPage() {
  const { roomId, room, cloud, loading, progress, stage, complete, completeDisabled } =
    useProcessingViewModel()

  // Define processing stages in order
  const stages = [
    { key: 'preprocessing', label: 'Pre-processing' },
    { key: 'preflight', label: 'Preflight' },
    { key: 'segmentation', label: 'Geometric Segmentation' },
    { key: 'classification', label: 'RandLA Classification' },
    { key: 'handoff', label: 'Handoff to Model' },
    { key: 'model', label: 'Model Output' }
  ]

  // Find current stage index
  const currentStageIndex = stages.findIndex(s =>
    stage.toLowerCase().includes(s.key) ||
    stage.toLowerCase().includes(s.label.toLowerCase().replace(/ /g, '')))

  // Determine stage status
  const getStageStatus = (index: number) => {
    if (index < currentStageIndex) return 'done'
    if (index === currentStageIndex && currentStageIndex >= 0) return 'running'
    return ''
  }

  return (
    <StudioShell
      title="Processing Point Cloud"
      subtitle={`${roomLabel(room)} / DEMO JOB`}
      activeRoomId={roomId}
      inspector={<ViewInspector room={room} mode="raw" cloud={cloud} />}>
      <div className="processing-underlay">
        <PointCloudViewer cloud={cloud} mode="raw" loading={loading} />
        <section className="processing-modal" data-tour="processing-modal">
          <div className="spinner" />
          <p className="eyebrow">PROCESSING POINT CLOUD</p>
          <h1>{roomLabel(room)}</h1>
          <div className="progress-label">
            <span>{stage}</span>
            <strong>{progress}%</strong>
          </div>
          <progress value={progress} max={100} />
          <ul className="stage-list">
            {stages.map((s, i) => (
              <li key={s.key} className={getStageStatus(i)}>
                {getStageStatus(i) === 'done' ? (
                  <Check size={13} />
                ) : getStageStatus(i) === 'running' ? (
                  <RotateCcw size={13} />
                ) : (
                  <span className="stage-indicator" />
                )}
                {s.label}
              </li>
            ))}
          </ul>
          <button
            className="primary-action"
            type="button"
            onClick={complete}
            disabled={completeDisabled}
            data-tour="open-segmented"
          >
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
    reviewedPlan,
    reviewedDrawPlanPath,
    backendJobId,
    saveReviewDecisions,
    addActivity,
    recordManualClassification,
  } = useReviewViewModel()
  const [focusedSegmentIndex, setFocusedSegmentIndex] = useState<number | null>(null)
  const [manualMenu, setManualMenu] = useState<SegmentSelection | null>(null)
  const [manualLabels, setManualLabels] = useState<Record<number, string>>({})
  const [approvedSegments, setApprovedSegments] = useState<Set<number>>(new Set())
  const [confirmedSegments, setConfirmedSegments] = useState<Set<number>>(new Set())
  const [savingReview, setSavingReview] = useState(false)
  const [reviewSaveError, setReviewSaveError] = useState<string | null>(null)
  const [drawState, setDrawState] = useState<'idle' | 'queued' | 'executing' | 'succeeded' | 'rejected' | 'failed'>('idle')
  const [drawRequestId, setDrawRequestId] = useState<string | null>(null)
  const [drawMessage, setDrawMessage] = useState<string | null>(null)
  const reviewLabelOptions = [
    'Wall',
    'Floor',
    'Ceiling',
    'Column',
    'Door',
    'Window',
    'HvacCandidate',
    'Clutter',
  ]

  const openManualMenu = (selection: SegmentSelection) => {
    setFocusedSegmentIndex(selection.segmentIndex)
    setManualMenu(selection)
  }

  const classifySegment = (segmentIndex: number, label: string) => {
    if (!label) {
      return
    }

    setManualLabels((current) => ({ ...current, [segmentIndex]: label }))
    setApprovedSegments((current) => {
      const next = new Set(current)
      next.delete(segmentIndex)
      return next
    })
    setManualMenu(null)
    recordManualClassification(segmentIndex, label)
  }
  const toggleApproval = (segmentIndex: number, checked: boolean) => {
    setApprovedSegments((current) => {
      const next = new Set(current)
      if (checked) {
        next.add(segmentIndex)
      } else {
        next.delete(segmentIndex)
      }
      return next
    })
    if (checked) {
      setManualLabels((current) => {
        const next = { ...current }
        delete next[segmentIndex]
        return next
      })
    }
  }
  const pendingResolvedSegments = [
    ...new Set([
      ...Object.keys(manualLabels).map(Number),
      ...approvedSegments,
    ]),
  ].filter((segmentIndex) => !confirmedSegments.has(segmentIndex))
  const visibleReviewItems = reviewItems.filter((item) => !confirmedSegments.has(item.segmentIndex))
  const drawBusy = drawState === 'queued' || drawState === 'executing'
  const hasReviewedActionPlan = Boolean(reviewedDrawPlanPath.trim())
  const hasReviewedPreview = Boolean(reviewedPlan?.reviewed_execution_preview_path?.trim())
  const drawReady = hasReviewedActionPlan && Boolean(reviewedPlan?.draw_eligible || hasReviewedPreview)
  const drawDisabled = !drawReady || !backendJobId || drawBusy
  const drawButtonLabel = drawState === 'queued'
    ? 'Queued in Revit...'
    : drawState === 'executing'
      ? 'Creating Revit Elements...'
      : 'Create Revit Elements'

  useEffect(() => addHostNotificationListener((notification: HostNotification) => {
    if (notification.type !== 'draw_state_changed') {
      return
    }
    if (drawRequestId && notification.request_id && notification.request_id !== drawRequestId) {
      return
    }

    const state = String(notification.payload.state ?? '')
    if (
      state !== 'queued' &&
      state !== 'executing' &&
      state !== 'succeeded' &&
      state !== 'rejected' &&
      state !== 'failed'
    ) {
      return
    }

    const message = String(notification.payload.message ?? '')
    setDrawState(state)
    setDrawMessage(message || null)
    if (notification.request_id) {
      setDrawRequestId(notification.request_id)
    }
    if (state === 'succeeded') {
      const resultPath = String(notification.payload.result_path ?? '')
      addActivity(
        resultPath
          ? `Revit elements created. Result: ${resultPath}`
          : 'Revit elements created from reviewed normalized shell plan.',
        'success',
      )
    } else if (state === 'rejected' || state === 'failed') {
      addActivity(message || 'Revit element creation did not complete.', 'warning')
    }
  }), [addActivity, drawRequestId])

  const confirmResolvedElements = async () => {
    if (!pendingResolvedSegments.length) {
      return
    }

    setSavingReview(true)
    setReviewSaveError(null)
    try {
      const decisions = pendingResolvedSegments.flatMap<RevitReviewDecision>((segmentIndex) => {
        const item = reviewItems.find((entry) => entry.segmentIndex === segmentIndex)
        const newLabel = manualLabels[segmentIndex]
        if (!item) {
          return []
        }

        if (!newLabel && approvedSegments.has(segmentIndex)) {
          return [{
            source_id: item.sourceId,
            decision: 'approve' as const,
            new_label: item.label,
            confidence_override: 1,
            reason: 'User confirmed the existing low-confidence classification in Review BIM UI',
          }]
        }

        if (!newLabel) {
          return []
        }

        return [{
          source_id: item.sourceId,
          decision: newLabel === 'Clutter' ? 'ignore' as const : 'reclassify' as const,
          new_label: newLabel,
          confidence_override: 1,
          reason: 'User manually reclassified in Review BIM UI',
        }]
      })

      await saveReviewDecisions(roomId, decisions)
      setConfirmedSegments((current) => new Set([...current, ...pendingResolvedSegments]))
      setApprovedSegments((current) => {
        const next = new Set(current)
        pendingResolvedSegments.forEach((segmentIndex) => next.delete(segmentIndex))
        return next
      })
    } catch (error) {
      setReviewSaveError(error instanceof Error ? error.message : 'Could not save review decisions.')
    } finally {
      setSavingReview(false)
    }
  }

  const createRevitElements = () => {
    if (!reviewedDrawPlanPath || !backendJobId || drawBusy) {
      if (reviewedPlan?.reviewed_normalized_room_shell_plan_path && !reviewedDrawPlanPath) {
        setReviewSaveError(
          'Create Revit Elements requires the saved *_normalized_room_shell_plan_reviewed.json artifact.',
        )
      }
      return
    }

    try {
      setReviewSaveError(null)
      setDrawMessage(null)
      const requestId = drawActionPlan(
        reviewedDrawPlanPath,
        { jobId: backendJobId },
      )
      setDrawRequestId(requestId)
      setDrawState('queued')
    } catch (error) {
      setReviewSaveError(error instanceof Error ? error.message : 'Could not send reviewed draw plan to Revit.')
      setDrawState('failed')
    }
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
        <div className="heading-actions">
          <button
            className="secondary-action"
            type="button"
            disabled={!pendingResolvedSegments.length || savingReview}
            onClick={() => void confirmResolvedElements()}
            data-tour="save-review"
          >
            {savingReview ? 'Saving Review...' : 'Save Review Decisions'}
          </button>
          <button
            className="primary-action"
            type="button"
            disabled={drawDisabled}
            onClick={createRevitElements}
            data-tour="draw-revit"
          >
            {drawButtonLabel}
          </button>
        </div>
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
        <section className="issue-table" data-tour="review-table">
          <header>
            <span>
              <TriangleAlert size={14} /> REVIEW REQUIRED / {visibleReviewItems.length} ITEMS
            </span>
            <small>Low confidence threshold: {Math.round(reviewThreshold * 100)}%</small>
          </header>
          <div className="review-batch-toolbar" data-tour="review-checkbox">
            <span>{pendingResolvedSegments.length} resolved pending confirmation</span>
          </div>
          {reviewSaveError && <p className="inline-error">{reviewSaveError}</p>}
          {drawMessage && <p className="inline-error">{drawMessage}</p>}
          {reviewedPlan && (
            <p className="review-saved-note">
              Reviewed draw plan ready: {reviewedDrawPlanPath || reviewedPlan.reviewed_normalized_room_shell_plan_path}
            </p>
          )}
          {visibleReviewItems.length === 0 && (
            <p className="issue-empty" data-tour="review-classify-select">
              No review-required or low-confidence segments found for this scan.
            </p>
          )}
          {visibleReviewItems.map((item) => (
            <div
              className={focusedSegmentIndex === item.segmentIndex ? 'issue-row focused' : 'issue-row'}
              key={`${item.segmentIndex}-${item.reviewKind}`}
              onClick={() => setFocusedSegmentIndex(item.segmentIndex)}
            >
              <span className="issue-approval-cell">
                {item.reviewKind === 'review_required' || item.label === 'ReviewRequired' ? null : (
                  <input
                    type="checkbox"
                    aria-label={`Confirm ${item.element}`}
                    checked={approvedSegments.has(item.segmentIndex)}
                    onChange={(event) => toggleApproval(item.segmentIndex, event.target.checked)}
                    onClick={(event) => event.stopPropagation()}
                  />
                )}
              </span>
              <strong>{manualLabels[item.segmentIndex] ?? item.element}</strong>
              <span>{item.reason}</span>
              <small>{item.confidence === null ? '--' : `${Math.round(item.confidence * 100)}%`}</small>
              <select
                value={manualLabels[item.segmentIndex] ?? ''}
                onChange={(event) => classifySegment(item.segmentIndex, event.target.value)}
                data-tour="review-classify-select"
              >
                <option value="" disabled>Classify as...</option>
                {reviewLabelOptions.map((label) => (
                  <option value={label} key={label}>{label}</option>
                ))}
              </select>
            </div>
          ))}
        </section>
      </div>
    </StudioShell>
  )
}
