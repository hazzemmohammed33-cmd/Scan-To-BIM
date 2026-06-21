import {
  ArrowRight,
  Check,
  FileInput,
  RotateCcw,
  TriangleAlert,
  Upload,
  X,
} from 'lucide-react'
import { useCallback, useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { AIChatPanel } from '../components/AIChatPanel.tsx'
import {
  addHostNotificationListener,
  addReviewedPlanToQueue,
  resolveAndDrawQueue,
} from '../bridge/revitHostBridge.ts'
import { PointCloudViewer, type SegmentSelection } from '../components/PointCloudViewer.tsx'
import { StudioShell } from '../components/StudioShell.tsx'
import type {
  HostNotification,
  RevitReviewDecision,
  ReviewDecisionState,
  RoomScan,
  ViewerMode,
  XyzPointCloud,
} from '../domain/models.ts'
import { processingStageStatus, processingStages } from './processingStages.ts'
import {
  roomLabel,
  useImportViewModel,
  useInspectorViewModel,
  useProcessingViewModel,
  useReviewViewModel,
  useViewerViewModel,
} from '../viewModels/studioViewModels.ts'

const REVIEW_MESSAGE_TIMEOUT_MS = 5000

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
      <Link className={mode === 'raw' ? 'selected' : ''} to={`/workspace/${roomId}`}>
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
    importedFormat,
    fileAccept,
    acceptFile,
    dropFile,
    previewRawScan,
    previewDisabled,
    previewing,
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
        <label className="primary-action">
          <FileInput size={14} /> Browse Scan Source
          <input hidden type="file" accept={fileAccept} onChange={(event) => acceptFile(event.target.files?.[0])} />
        </label>
        <div className="format-row">
          <strong>XYZ</strong>
          <strong>TXT</strong>
          <strong>E57</strong>
        </div>
      </section>
      <section className="source-summary">
        <p className="panel-label">FILE SUMMARY</p>
        <div>
          <span>{fileName || 'Select an XYZ, TXT, or E57 source'}</span>
<span>
             {fileName
               ? importedFormat === 'e57'
                 ? 'Ready for preview (backend conversion required)'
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
             {previewing ? 'Converting E57…' : <>Preview Raw Scan <ArrowRight size={14} /></>}
           </button>
        </div>
      </section>
    </StudioShell>
  )
}

export function ProcessingPage() {
  const { roomId, room, cloud, loading, progress, stage, randLaStatus, complete, completeDisabled } =
    useProcessingViewModel()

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
          <div
            className="processing-progress"
            role="progressbar"
            aria-label="Point-cloud processing progress"
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={progress}
          >
            <div className="processing-progress-value" style={{ width: `${progress}%` }} />
          </div>
          <ul className="stage-list">
            {processingStages.map((processingStage, index) => {
              const status = processingStageStatus(index, stage, progress, randLaStatus)
              return (
                <li key={processingStage.key} className={status} data-stage-status={status}>
                  {status === 'done' ? (
                    <Check size={13} aria-hidden="true" />
                  ) : status === 'failed' ? (
                    <X size={13} aria-hidden="true" />
                  ) : status === 'running' ? (
                    <RotateCcw size={13} aria-hidden="true" />
                  ) : (
                    <span className="stage-indicator" />
                  )}
                  {processingStage.label}
                </li>
              )
            })}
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
    reviewQueue,
    reviewQueueLoading,
    reviewQueueError,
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
  const [actionDecisions, setActionDecisions] = useState<Record<string, ReviewDecisionState>>({})
  const [savingReview, setSavingReview] = useState(false)
  const [reviewSaveError, setReviewSaveError] = useState<string | null>(null)
  const [queueState, setQueueState] = useState<'idle' | 'queued' | 'executing' | 'succeeded' | 'rejected' | 'failed'>('idle')
  const [queueRequestId, setQueueRequestId] = useState<string | null>(null)
  const [queueMessage, setQueueMessage] = useState<string | null>(null)
  const queueMessageTimeoutRef = useRef<number | null>(null)
  const reviewSaveErrorTimeoutRef = useRef<number | null>(null)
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
  const segmentIndexesFromSourceIds = (sourceIds: string[]) => [
    ...new Set(
      sourceIds.flatMap((sourceId) =>
        [...sourceId.matchAll(/segment_(\d+)/gi)].map((match) => Number(match[1])),
      ),
    ),
  ].filter(Number.isInteger)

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
  const blockingItems = reviewQueue?.items ?? []
  const selectedActionCount = blockingItems.filter(
    (item) => actionDecisions[item.action_id] === 'approved' ||
      actionDecisions[item.action_id] === 'rejected',
  ).length
  const queueBusy = queueState === 'queued' || queueState === 'executing'
  const hasReviewedActionPlan = Boolean(reviewedDrawPlanPath.trim())
  const hasReviewedPreview = Boolean(reviewedPlan?.reviewed_execution_preview_path?.trim())
  const drawReady = hasReviewedActionPlan && Boolean(reviewedPlan?.draw_eligible || hasReviewedPreview)
  const queueDisabled = !drawReady || !backendJobId || queueBusy
  const resolveQueueDisabled = !hasReviewedActionPlan || !backendJobId || queueBusy
  const addQueueButtonLabel = queueState === 'queued'
    ? 'Adding to Queue...'
    : queueState === 'succeeded'
      ? 'Added to Queue'
      : 'Add to Draw Queue'
  const resolveQueueButtonLabel = queueState === 'queued'
    ? 'Resolving Queue...'
    : queueState === 'executing'
      ? 'Drawing Queue...'
      : 'Resolve and Draw Queue'

  const focusReviewAction = (sourceIds: string[]) => {
    const segmentIndexes = segmentIndexesFromSourceIds(sourceIds)
    const segmentIndex = segmentIndexes.find((candidate) =>
      cloud?.segments?.some((segment) => segment.segmentIndex === candidate),
    ) ?? segmentIndexes[0]

    if (segmentIndex === undefined) {
      return
    }

    setFocusedSegmentIndex(segmentIndex)
    setManualMenu(null)
  }

  const clearQueueMessageTimeout = useCallback(() => {
    if (queueMessageTimeoutRef.current !== null) {
      window.clearTimeout(queueMessageTimeoutRef.current)
      queueMessageTimeoutRef.current = null
    }
  }, [])

  const clearReviewSaveErrorTimeout = useCallback(() => {
    if (reviewSaveErrorTimeoutRef.current !== null) {
      window.clearTimeout(reviewSaveErrorTimeoutRef.current)
      reviewSaveErrorTimeoutRef.current = null
    }
  }, [])

  const showQueueMessage = useCallback((message: string | null) => {
    clearQueueMessageTimeout()
    setQueueMessage(message)

    if (message) {
      queueMessageTimeoutRef.current = window.setTimeout(() => {
        queueMessageTimeoutRef.current = null
        setQueueMessage(null)
      }, REVIEW_MESSAGE_TIMEOUT_MS)
    }
  }, [clearQueueMessageTimeout])

  const showReviewSaveError = useCallback((message: string | null) => {
    clearReviewSaveErrorTimeout()
    setReviewSaveError(message)

    if (message) {
      reviewSaveErrorTimeoutRef.current = window.setTimeout(() => {
        reviewSaveErrorTimeoutRef.current = null
        setReviewSaveError(null)
      }, REVIEW_MESSAGE_TIMEOUT_MS)
    }
  }, [clearReviewSaveErrorTimeout])

  useEffect(() => {
    return () => {
      clearQueueMessageTimeout()
      clearReviewSaveErrorTimeout()
    }
  }, [clearQueueMessageTimeout, clearReviewSaveErrorTimeout])

  useEffect(() => addHostNotificationListener((notification: HostNotification) => {
    if (notification.type !== 'draw_state_changed') {
      return
    }
    const notificationRequestId = notification.request_id ?? ''
    const isQueueRequest = Boolean(queueRequestId && notificationRequestId === queueRequestId)
    if (!isQueueRequest) {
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
    const resultPath = String(notification.payload.result_path ?? '')

    if (isQueueRequest) {
      setQueueState(state)
      showQueueMessage(message || null)
      if (notificationRequestId) {
        setQueueRequestId(notificationRequestId)
      }
      if (state === 'succeeded') {
        addActivity(
          resultPath
            ? `Continuity queue completed. Result: ${resultPath}`
            : 'Continuity draw queue completed.',
          'success',
        )
      } else if (state === 'rejected' || state === 'failed') {
        addActivity(message || 'Continuity draw queue did not complete.', 'warning')
      }
    }
  }), [addActivity, queueRequestId, showQueueMessage])

  const saveClassificationCorrections = async () => {
    if (!pendingResolvedSegments.length) {
      return
    }

    setSavingReview(true)
    showReviewSaveError(null)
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
      showReviewSaveError(error instanceof Error ? error.message : 'Could not save review decisions.')
    } finally {
      setSavingReview(false)
    }
  }

  const confirmRequiredActions = async () => {
    if (!reviewQueue || selectedActionCount !== blockingItems.length) {
      return
    }

    setSavingReview(true)
    showReviewSaveError(null)
    try {
      const decisions = blockingItems.map<RevitReviewDecision>((item) => {
        const state = actionDecisions[item.action_id]
        return {
          action_id: item.action_id,
          decision: state === 'approved' ? 'approve' : 'reject',
          state,
          reason: `User ${state} normalized Revit action in Review BIM UI`,
        }
      })
      await saveReviewDecisions(roomId, decisions, {
        kind: 'normalized_room_shell_plan.json',
        path: reviewQueue.source_plan_path,
        identity: reviewQueue.source_plan_identity,
      })
      setActionDecisions({})
    } catch (error) {
      showReviewSaveError(error instanceof Error ? error.message : 'Could not save Revit approvals.')
    } finally {
      setSavingReview(false)
    }
  }

  const addToDrawQueue = () => {
    if (!reviewedDrawPlanPath || !backendJobId || queueBusy) {
      if (reviewedPlan?.reviewed_normalized_room_shell_plan_path && !reviewedDrawPlanPath) {
        showReviewSaveError(
          'Add to Draw Queue requires the saved *_normalized_room_shell_plan_reviewed.json artifact.',
        )
      }
      return
    }

    try {
      showReviewSaveError(null)
      showQueueMessage(null)
      const requestId = addReviewedPlanToQueue(
        reviewedDrawPlanPath,
        { jobId: backendJobId },
      )
      setQueueRequestId(requestId)
      setQueueState('queued')
      addActivity('Reviewed room sent to the continuity draw queue.', 'info')
    } catch (error) {
      showReviewSaveError(error instanceof Error ? error.message : 'Could not add reviewed room to the draw queue.')
      setQueueState('failed')
    }
  }

  const resolveQueueAndDraw = () => {
    if (!reviewedDrawPlanPath || !backendJobId || queueBusy) {
      if (reviewedPlan?.reviewed_normalized_room_shell_plan_path && !reviewedDrawPlanPath) {
        showReviewSaveError(
          'Resolve and Draw Queue requires at least one saved reviewed draw plan artifact.',
        )
      }
      return
    }

    try {
      showReviewSaveError(null)
      showQueueMessage(null)
      const requestId = resolveAndDrawQueue(
        reviewedDrawPlanPath,
        { jobId: backendJobId },
      )
      setQueueRequestId(requestId)
      setQueueState('queued')
      addActivity('Continuity queue resolve and draw request sent to Revit host.', 'info')
    } catch (error) {
      showReviewSaveError(error instanceof Error ? error.message : 'Could not resolve and draw the continuity queue.')
      setQueueState('failed')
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
            disabled={
              !reviewQueue ||
              selectedActionCount !== blockingItems.length ||
              savingReview
            }
            onClick={() => void confirmRequiredActions()}
            data-tour="save-review"
          >
            {savingReview ? 'Saving Review...' : 'Save Review Decisions'}
          </button>
          <button
            className="secondary-action"
            type="button"
            disabled={queueDisabled}
            onClick={addToDrawQueue}
            data-tour="add-draw-queue"
          >
            {addQueueButtonLabel}
          </button>
          <button
            className="primary-action"
            type="button"
            disabled={resolveQueueDisabled}
            onClick={resolveQueueAndDraw}
            data-tour="resolve-draw-queue"
          >
            {resolveQueueButtonLabel}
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
              <TriangleAlert size={14} /> REVIEW REQUIRED / {reviewQueue?.pending_count ?? 0} ITEMS
            </span>
            <small>Only actions blocking Revit drawing appear here</small>
          </header>
          <div className="review-batch-toolbar" data-tour="review-checkbox">
            <span>{selectedActionCount} of {blockingItems.length} decisions selected</span>
          </div>
          {reviewSaveError && <p className="inline-error">{reviewSaveError}</p>}
          {reviewQueueError && <p className="inline-error">{reviewQueueError}</p>}
          {queueMessage && <p className="inline-error">{queueMessage}</p>}
          {reviewedPlan && (
            <p className="review-saved-note">
              Reviewed draw plan ready: {reviewedDrawPlanPath || reviewedPlan.reviewed_normalized_room_shell_plan_path}
            </p>
          )}
          {reviewQueueLoading && <p className="issue-empty">Loading normalized Revit review queue...</p>}
          {!reviewQueueLoading && blockingItems.length === 0 && (
            <p className="issue-empty" data-tour="review-classify-select">
              No normalized Revit actions require approval.
            </p>
          )}
          {blockingItems.map((item) => (
            <div
              className={
                segmentIndexesFromSourceIds(item.source_ids).includes(focusedSegmentIndex ?? -1)
                  ? 'issue-row issue-row-action focused'
                  : 'issue-row issue-row-action'
              }
              key={item.action_id}
              role="button"
              tabIndex={0}
              onClick={() => focusReviewAction(item.source_ids)}
              onKeyDown={(event) => {
                if (event.key === 'Enter' || event.key === ' ') {
                  event.preventDefault()
                  focusReviewAction(item.source_ids)
                }
              }}
            >
              <strong>{item.action.replaceAll('_', ' ')}</strong>
              <span>{item.reason}</span>
              <small>{Math.round(item.confidence * 100)}% · {item.provenance || 'deterministic'}</small>
              <select
                value={actionDecisions[item.action_id] ?? 'pending'}
                onClick={(event) => event.stopPropagation()}
                onKeyDown={(event) => event.stopPropagation()}
                onChange={(event) => setActionDecisions((current) => ({
                  ...current,
                  [item.action_id]: event.target.value as ReviewDecisionState,
                }))}
                aria-label={`Decision for ${item.action_id}`}
              >
                <option value="pending">Choose...</option>
                <option value="approved">Approve</option>
                <option value="rejected">Reject</option>
              </select>
            </div>
          ))}
          <details>
            <summary>
              Classification diagnostics ({visibleReviewItems.length}, threshold {Math.round(reviewThreshold * 100)}%)
            </summary>
            <div className="review-batch-toolbar">
              <button
                className="secondary-action"
                type="button"
                disabled={!pendingResolvedSegments.length || savingReview}
                onClick={() => void saveClassificationCorrections()}
              >
                Save Classification Corrections
              </button>
            </div>
            {visibleReviewItems.map((item) => (
              <div
                className={
                  focusedSegmentIndex === item.segmentIndex
                    ? 'issue-row issue-row-classification focused'
                    : 'issue-row issue-row-classification'
                }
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
          </details>
          <details>
            <summary>Topology diagnostics ({reviewQueue?.diagnostics.length ?? 0}, non-blocking)</summary>
            {(reviewQueue?.diagnostics ?? []).map((item, index) => (
              <div className="issue-row issue-row-diagnostic" key={`${item.item_kind}-${index}`}>
                <strong>{item.item_kind}</strong>
                <span>{item.reason}</span>
                <small>{Math.round(item.confidence * 100)}%</small>
              </div>
            ))}
          </details>
        </section>
      </div>
    </StudioShell>
  )
}
