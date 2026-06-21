import { useEffect, useState, type DragEvent } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import type {
  ClassificationReviewItem,
  ColorLegendEntry,
  ExportReadiness,
  PipelineArtifact,
  ProcessingDirectives,
  RevitMapping,
  RevitReviewQueueResponse,
  RoomScan,
  ViewerMode,
  XyzPointCloud,
} from '../domain/models.ts'
import { pipelineApiClient } from '../api/pipelineApi.ts'
import { studioDataProvider } from '../services/studioServices.ts'
import { useStudioState } from '../state/StudioState.tsx'
import {
  randLaOutcomeFromReviewArtifact,
  type RandLaStatus,
} from '../state/randLaStatus.ts'

export function roomLabel(room: RoomScan | undefined) {
  return room?.name ?? 'No room loaded'
}

export function validXyzFile(file: File | undefined): file is File {
  return Boolean(file?.name.toLowerCase().match(/\.(xyz|txt)$/))
}

export function validBackendUploadFile(file: File | undefined): file is File {
  return Boolean(file?.name.toLowerCase().match(/\.(xyz|txt|e57)$/))
}

export type ImportFormatOption = 'auto' | 'xyz' | 'txt' | 'e57'

export function detectImportFormat(file: File | undefined): ImportFormatOption {
  const lowerName = file?.name.toLowerCase() ?? ''
  if (lowerName.endsWith('.e57')) {
    return 'e57'
  }

  if (lowerName.endsWith('.txt')) {
    return 'txt'
  }

  if (lowerName.endsWith('.xyz')) {
    return 'xyz'
  }

  return 'auto'
}

function artifactJobId(artifact: PipelineArtifact) {
  const suffix = `-${artifact.kind}`
  return artifact.id.endsWith(suffix) ? artifact.id.slice(0, -suffix.length) : null
}

const reviewedDrawPlanSuffix = '_normalized_room_shell_plan_reviewed.json'

export function isReviewedRevitDrawPlanPath(path: string | undefined | null) {
  return Boolean(path?.trim().toLowerCase().endsWith(reviewedDrawPlanSuffix))
}

function parseCsvLine(line: string) {
  const values: string[] = []
  let current = ''
  let quoted = false

  for (let index = 0; index < line.length; index += 1) {
    const character = line[index]
    const next = line[index + 1]

    if (character === '"' && quoted && next === '"') {
      current += '"'
      index += 1
    } else if (character === '"') {
      quoted = !quoted
    } else if (character === ',' && !quoted) {
      values.push(current)
      current = ''
    } else {
      current += character
    }
  }

  values.push(current)
  return values
}

function visualLegendLabel(label: string) {
  switch (label) {
    case 'Wall':
    case 'WallCandidate':
    case 'FinishSurface':
    case 'FinishSurfaceCandidate':
      return 'Wall'
    case 'FloorCandidate':
      return 'Floor'
    case 'CeilingCandidate':
      return 'Ceiling'
    default:
      return label
  }
}

export function parseClassificationColorLegend(csv: string): ColorLegendEntry[] {
  const lines = csv.split(/\r?\n/).filter((line) => line.trim())
  const header = lines[0] ? parseCsvLine(lines[0]) : []
  const labelIndex = header.indexOf('label')
  const redIndex = header.indexOf('palette_r')
  const greenIndex = header.indexOf('palette_g')
  const blueIndex = header.indexOf('palette_b')
  if (labelIndex < 0 || redIndex < 0 || greenIndex < 0 || blueIndex < 0) {
    return []
  }

  const entries = new Map<string, ColorLegendEntry>()
  for (const line of lines.slice(1)) {
    const values = parseCsvLine(line)
    const label = values[labelIndex]?.trim()
    const red = Number(values[redIndex])
    const green = Number(values[greenIndex])
    const blue = Number(values[blueIndex])
    if (!label || !Number.isFinite(red) || !Number.isFinite(green) || !Number.isFinite(blue)) {
      continue
    }

    const displayLabel = visualLegendLabel(label)
    const key = `${displayLabel}:${red}:${green}:${blue}`
    const existing = entries.get(key)
    if (existing) {
      existing.count += 1
    } else {
      entries.set(key, { label: displayLabel, color: [red, green, blue], count: 1 })
    }
  }

  const preferredOrder = [
    'Ceiling',
    'Floor',
    'FinishSurface',
    'Wall',
    'Door',
    'Window',
    'Beam',
    'Column',
    'Pipe',
    'Duct',
    'HvacCandidate',
    'Stair',
    'ReviewRequired',
    'Clutter',
    'Unknown',
  ]

  return [...entries.values()].sort((left, right) => {
    const leftOrder = preferredOrder.indexOf(left.label)
    const rightOrder = preferredOrder.indexOf(right.label)
    if (leftOrder !== rightOrder) {
      return (leftOrder === -1 ? preferredOrder.length : leftOrder) -
        (rightOrder === -1 ? preferredOrder.length : rightOrder)
    }
    return left.label.localeCompare(right.label)
  })
}

export const classificationReviewConfidenceThreshold = 0.85

const labelsByExcludedElement: Record<string, string[]> = {
  walls: ['Wall', 'WallCandidate', 'FinishSurface', 'FinishSurfaceCandidate'],
  wall: ['Wall', 'WallCandidate', 'FinishSurface', 'FinishSurfaceCandidate'],
  floors: ['Floor', 'FloorCandidate'],
  floor: ['Floor', 'FloorCandidate'],
  ceilings: ['Ceiling', 'CeilingCandidate'],
  ceiling: ['Ceiling', 'CeilingCandidate'],
  doors: ['Door'],
  door: ['Door'],
  windows: ['Window'],
  window: ['Window'],
  columns: ['Column'],
  column: ['Column'],
  beams: ['Beam'],
  beam: ['Beam'],
  structural: ['Column', 'Beam'],
  hvac: ['HvacCandidate', 'Pipe', 'Duct'],
}

export function labelsForExcludedElements(excludedElements: string[] = []) {
  return new Set(
    excludedElements.flatMap((element) => labelsByExcludedElement[element.trim().toLowerCase()] ?? []),
  )
}

function formatSegmentElement(label: string, segmentIndex: number) {
  const cleanLabel = visualLegendLabel(label || 'Segment').replace(/([a-z])([A-Z])/g, '$1 $2')
  return `${cleanLabel} ${String(segmentIndex).padStart(2, '0')}`
}

export function parseClassificationReviewItems(
  csv: string,
  threshold = classificationReviewConfidenceThreshold,
  excludedElements: string[] = [],
): ClassificationReviewItem[] {
  const excludedLabels = labelsForExcludedElements(excludedElements)
  const lines = csv.split(/\r?\n/).filter((line) => line.trim())
  const header = lines[0] ? parseCsvLine(lines[0]) : []
  const index = (name: string) => header.indexOf(name)
  const segmentIndex = index('segment_index')
  const labelIndex = index('label')
  const confidenceIndex = index('confidence')
  const fusionIndex = index('fusion_outcome')
  const fallbackReasonIndex = index('fallback_reason')
  const evidenceSummaryIndex = index('evidence_summary')
  if (segmentIndex < 0 || labelIndex < 0) {
    return []
  }

  return lines.slice(1).flatMap((line) => {
    const values = parseCsvLine(line)
    const rawSegmentIndex = Number(values[segmentIndex])
    const rawLabel = values[labelIndex]?.trim()
    if (!Number.isInteger(rawSegmentIndex) || !rawLabel) {
      return []
    }
    if (rawLabel === 'Clutter') {
      return []
    }
    if (excludedLabels.has(rawLabel) || excludedLabels.has(visualLegendLabel(rawLabel))) {
      return []
    }

    const confidence = confidenceIndex >= 0 ? Number(values[confidenceIndex]) : Number.NaN
    const normalizedConfidence = Number.isFinite(confidence) ? confidence : null
    const fusionOutcome = fusionIndex >= 0 ? values[fusionIndex]?.trim() : ''
    const fallbackReason = fallbackReasonIndex >= 0 ? values[fallbackReasonIndex]?.trim() : ''
    const evidenceSummary = evidenceSummaryIndex >= 0 ? values[evidenceSummaryIndex]?.trim() : ''
    const isReviewRequired = rawLabel === 'ReviewRequired'
    if (!isReviewRequired && (normalizedConfidence === null || normalizedConfidence >= threshold)) {
      return []
    }

    const reason = isReviewRequired
      ? fallbackReason || evidenceSummary || fusionOutcome || 'Marked review required'
      : `Low confidence below ${Math.round(threshold * 100)}% threshold`

    return [{
      segmentIndex: rawSegmentIndex,
      sourceId: `segment_${String(rawSegmentIndex).padStart(6, '0')}`,
      element: formatSegmentElement(rawLabel, rawSegmentIndex),
      label: rawLabel,
      confidence: normalizedConfidence,
      reason,
      reviewKind: isReviewRequired ? 'review_required' as const : 'low_confidence' as const,
    }]
  })
}

export function excludedSegmentIndexesFromClassificationCsv(
  csv: string,
  excludedElements: string[] = [],
) {
  const excludedLabels = labelsForExcludedElements(excludedElements)
  if (!excludedLabels.size) {
    return new Set<number>()
  }

  const lines = csv.split(/\r?\n/).filter((line) => line.trim())
  const header = lines[0] ? parseCsvLine(lines[0]) : []
  const segmentIndex = header.indexOf('segment_index')
  const labelIndex = header.indexOf('label')
  if (segmentIndex < 0 || labelIndex < 0) {
    return new Set<number>()
  }

  const result = new Set<number>()
  for (const line of lines.slice(1)) {
    const values = parseCsvLine(line)
    const rawSegmentIndex = Number(values[segmentIndex])
    const rawLabel = values[labelIndex]?.trim()
    if (
      Number.isInteger(rawSegmentIndex) &&
      rawLabel &&
      (excludedLabels.has(rawLabel) || excludedLabels.has(visualLegendLabel(rawLabel)))
    ) {
      result.add(rawSegmentIndex)
    }
  }
  return result
}

export function filterPointCloudByExcludedSegments(
  cloud: XyzPointCloud | null,
  excludedSegmentIndexes: Set<number>,
) {
  if (!cloud || !cloud.segmentIds || excludedSegmentIndexes.size === 0) {
    return cloud
  }

  const positions: number[] = []
  const colors: number[] = []
  const segmentIds: number[] = []
  const segments = new Map<number, NonNullable<XyzPointCloud['segments']>[number]>()
  const min: [number, number, number] = [Infinity, Infinity, Infinity]
  const max: [number, number, number] = [-Infinity, -Infinity, -Infinity]

  for (let pointIndex = 0; pointIndex < cloud.renderedCount; pointIndex += 1) {
    const segmentId = cloud.segmentIds[pointIndex]
    if (excludedSegmentIndexes.has(segmentId)) {
      continue
    }

    const positionOffset = pointIndex * 3
    const x = cloud.positions[positionOffset]
    const y = cloud.positions[positionOffset + 1]
    const z = cloud.positions[positionOffset + 2]
    positions.push(x, y, z)
    colors.push(
      cloud.colors[positionOffset],
      cloud.colors[positionOffset + 1],
      cloud.colors[positionOffset + 2],
    )
    segmentIds.push(segmentId)
    min[0] = Math.min(min[0], x)
    min[1] = Math.min(min[1], y)
    min[2] = Math.min(min[2], z)
    max[0] = Math.max(max[0], x)
    max[1] = Math.max(max[1], y)
    max[2] = Math.max(max[2], z)
  }

  for (const segment of cloud.segments ?? []) {
    if (!excludedSegmentIndexes.has(segment.segmentIndex)) {
      segments.set(segment.segmentIndex, segment)
    }
  }

  const renderedCount = positions.length / 3
  if (renderedCount === 0) {
    min.fill(0)
    max.fill(0)
  }

  return {
    ...cloud,
    name: `${cloud.name} (filtered)`,
    positions: new Float32Array(positions),
    colors: new Float32Array(colors),
    segmentIds: segmentIds.length ? new Uint32Array(segmentIds) : undefined,
    segments: [...segments.values()],
    renderedCount,
    bounds: { min, max },
  }
}

export interface IntegrationEvidenceSummary {
  totalSegments: number
  labelCounts: Record<string, number>
  sourceCounts: Record<string, number>
  fusionOutcomeCounts: Record<string, number>
  learnedEvidenceStatusCounts: Record<string, number>
  acceptedModelPriorityCounts: Record<string, number>
  belowThresholdCounts: Record<string, number>
  reviewRequiredReasons: Record<string, number>
  beamEvidence: {
    acceptedModelPriority: number
    geometryOnlyReview: number
    belowThreshold: number
    unavailable: number
  }
}

export interface PreflightDiagnostic {
  pdPtsPerM3P10: number | null
  pdPtsPerM3P10Min: number | null
  pdP10AboveThreshold: boolean | null
  docP10: number | null
  docP10Min: number | null
  docP10AboveThreshold: boolean | null
  thresholdProfile: string | null
}

export interface RevitExecutionPreviewSummary {
  walls: number
  floors: number
  ceilings: number
  doors: number
  windows: number
  columns: number
  beams: number
  duplicatedFamilyTypes: number
  fallbackOpenings: number
  pendingApprovals: number
  reviewOnly: number
  coordinateStatus: string
}

function increment(counts: Record<string, number>, key: string | undefined) {
  const normalized = key?.trim()
  if (!normalized) {
    return
  }

  counts[normalized] = (counts[normalized] ?? 0) + 1
}

function readNumber(value: unknown): number | null {
  return typeof value === 'number' && Number.isFinite(value) ? value : null
}

function readBoolean(value: unknown): boolean | null {
  return typeof value === 'boolean' ? value : null
}

function readNestedRecord(value: unknown): Record<string, unknown> {
  return value && typeof value === 'object' && !Array.isArray(value) ? value as Record<string, unknown> : {}
}

export function parseIntegrationEvidenceSummary(csv: string): IntegrationEvidenceSummary {
  const lines = csv.split(/\r?\n/).filter((line) => line.trim())
  const header = lines[0] ? parseCsvLine(lines[0]) : []
  const index = (name: string) => header.indexOf(name)
  const labelIndex = index('label')
  const sourceIndex = index('source')
  const fusionIndex = index('fusion_outcome')
  const learnedStatusIndex = index('learned_evidence_status')
  const learnedMappedLabelIndex = index('learned_mapped_label')
  const fallbackReasonIndex = index('fallback_reason')
  if (labelIndex < 0) {
    return {
      totalSegments: 0,
      labelCounts: {},
      sourceCounts: {},
      fusionOutcomeCounts: {},
      learnedEvidenceStatusCounts: {},
      acceptedModelPriorityCounts: {},
      belowThresholdCounts: {},
      reviewRequiredReasons: {},
      beamEvidence: { acceptedModelPriority: 0, geometryOnlyReview: 0, belowThreshold: 0, unavailable: 0 },
    }
  }

  const summary: IntegrationEvidenceSummary = {
    totalSegments: 0,
    labelCounts: {},
    sourceCounts: {},
    fusionOutcomeCounts: {},
    learnedEvidenceStatusCounts: {},
    acceptedModelPriorityCounts: {},
    belowThresholdCounts: {},
    reviewRequiredReasons: {},
    beamEvidence: { acceptedModelPriority: 0, geometryOnlyReview: 0, belowThreshold: 0, unavailable: 0 },
  }

  for (const line of lines.slice(1)) {
    const values = parseCsvLine(line)
    const label = values[labelIndex]?.trim()
    const source = sourceIndex >= 0 ? values[sourceIndex]?.trim() : ''
    const fusionOutcome = fusionIndex >= 0 ? values[fusionIndex]?.trim() : ''
    const learnedStatus = learnedStatusIndex >= 0 ? values[learnedStatusIndex]?.trim() : ''
    const learnedMappedLabel = learnedMappedLabelIndex >= 0 ? values[learnedMappedLabelIndex]?.trim() : ''
    const fallbackReason = fallbackReasonIndex >= 0 ? values[fallbackReasonIndex]?.trim() : ''

    summary.totalSegments += 1
    increment(summary.labelCounts, label)
    increment(summary.sourceCounts, source)
    increment(summary.fusionOutcomeCounts, fusionOutcome)
    increment(summary.learnedEvidenceStatusCounts, learnedStatus)

    const priorityMatch = fusionOutcome?.match(/^learned_(.+)_priority_override$/)
    if (priorityMatch) {
      const priorityLabel = priorityMatch[1].replace(/(^|_)([a-z])/g, (_, __, char: string) => char.toUpperCase())
      increment(summary.acceptedModelPriorityCounts, priorityLabel)
    }

    if (learnedStatus === 'below_threshold') {
      increment(summary.belowThresholdCounts, learnedMappedLabel || label)
    }

    if (label === 'ReviewRequired') {
      increment(summary.reviewRequiredReasons, fallbackReason || fusionOutcome || 'review_required')
    }

    const beamRelated = label === 'Beam' ||
      learnedMappedLabel === 'Beam' ||
      fusionOutcome?.includes('beam') ||
      fallbackReason?.toLowerCase().includes('beam')

    if (beamRelated) {
      if (fusionOutcome === 'learned_beam_priority_override') {
        summary.beamEvidence.acceptedModelPriority += 1
      }
      if (fusionOutcome === 'geometry_structural_without_learned_support') {
        summary.beamEvidence.geometryOnlyReview += 1
      }
      if (fusionOutcome === 'below_learned_threshold' || learnedStatus === 'below_threshold') {
        summary.beamEvidence.belowThreshold += 1
      }
      if (learnedStatus === 'unavailable') {
        summary.beamEvidence.unavailable += 1
      }
    }
  }

  return summary
}

export function parsePreflightDiagnostic(json: string): PreflightDiagnostic {
  const parsed = JSON.parse(json) as Record<string, unknown>
  const passes = readNestedRecord(parsed.passes)
  const thresholds = readNestedRecord(parsed.thresholds)

  return {
    pdPtsPerM3P10: readNumber(parsed.pd_pts_per_m3_p10),
    pdPtsPerM3P10Min: readNumber(parsed.pd_pts_per_m3_p10_min ?? thresholds.pd_pts_per_m3_p10_min),
    pdP10AboveThreshold: readBoolean(passes.pd_p10_above_threshold ?? parsed.pd_p10_above_threshold),
    docP10: readNumber(parsed.doc_p10),
    docP10Min: readNumber(parsed.doc_p10_min ?? thresholds.doc_p10_min),
    docP10AboveThreshold: readBoolean(passes.doc_p10_above_threshold ?? parsed.doc_p10_above_threshold),
    thresholdProfile: typeof parsed.threshold_profile === 'string' ? parsed.threshold_profile : null,
  }
}

export function parseRevitExecutionPreviewSummary(json: string): RevitExecutionPreviewSummary {
  const parsed = JSON.parse(json) as Record<string, unknown>
  const counts = readNestedRecord(parsed.counts)
  const coordinate = readNestedRecord(parsed.coordinate_status)
  const number = (name: string) => readNumber(counts[name]) ?? 0
  const projected = Array.isArray(parsed.projected_actions)
    ? parsed.projected_actions.filter(
        (item): item is Record<string, unknown> =>
          Boolean(item) && typeof item === 'object' && !Array.isArray(item),
      )
    : []
  const reviewActions = Array.isArray(parsed.review_actions) ? parsed.review_actions.length : 0
  const deferredActions = Array.isArray(parsed.deferred_actions) ? parsed.deferred_actions.length : 0
  const rejections = Array.isArray(parsed.rejections) ? parsed.rejections.length : 0
  const duplicatedFamilyTypes = projected.filter((action) => {
    const parameters = readNestedRecord(action.parameters)
    const familyMatch = readNestedRecord(parameters.family_match)
    return typeof familyMatch.generated_type_name === 'string' &&
      familyMatch.generated_type_name.trim().length > 0
  }).length
  const openingKinds = projected.reduce<{ doors: number; windows: number }>(
    (result, action) => {
      const parameters = readNestedRecord(action.parameters)
      const opening = readNestedRecord(parameters.opening)
      const kind = typeof opening.kind === 'string' ? opening.kind.toLowerCase() : ''
      if (kind === 'door') result.doors += 1
      if (kind === 'window') result.windows += 1
      return result
    },
    { doors: 0, windows: 0 },
  )

  return {
    walls: number('would_create_wall'),
    floors: number('would_create_floor'),
    ceilings: number('would_create_ceiling'),
    doors: openingKinds.doors,
    windows: openingKinds.windows,
    columns: number('would_create_column'),
    beams: number('would_create_beam'),
    duplicatedFamilyTypes,
    fallbackOpenings: number('would_create_opening'),
    pendingApprovals: number('pending_or_rejected_approval'),
    reviewOnly: reviewActions + deferredActions + rejections,
    coordinateStatus:
      typeof coordinate.status === 'string'
        ? coordinate.status
        : typeof coordinate.source === 'string'
          ? coordinate.source
          : 'unspecified',
  }
}

export function usePointCloudViewModel(roomId: string, mode: ViewerMode) {
  const { source, revision } = useStudioState()
  const [cloud, setCloud] = useState<XyzPointCloud | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  // Return empty state if no roomId
  const effectiveRoomId = roomId || '__uninitialized__'

  useEffect(() => {
    let cancelled = false
    // A source or route change begins a new asynchronous local-asset read.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setLoading(true)
    setError('')
    const request =
      mode === 'raw'
        ? source.loadRaw(effectiveRoomId)
        : mode === 'segmented'
          ? source.loadSegmented(effectiveRoomId)
          : source.loadClassified(effectiveRoomId)

    void request
      .then((value) => {
        if (!cancelled) {
          setCloud(value)
        }
      })
      .catch((reason: unknown) => {
        if (!cancelled) {
          setCloud(null)
          setError(reason instanceof Error ? reason.message : 'Preview failed')
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false)
        }
      })

    return () => {
      cancelled = true
    }
  }, [effectiveRoomId, mode, revision, source])

return { cloud, loading, error }
}

function useClassificationCsv(roomId: string, enabled: boolean) {
  const { artifactsByRoom, artifactRevision, folders, rooms } = useStudioState()
  const [csv, setCsv] = useState('')
  const classificationArtifact = artifactsByRoom[roomId]?.find(
    (artifact) => artifact.kind === 'segment_classifications.csv',
  )
  const jobId = classificationArtifact ? artifactJobId(classificationArtifact) : null
  const room = rooms.find((entry) => entry.id === roomId)
  const folder = folders.find((entry) => entry.id === room?.folderId)
  const areaName = folder?.name.trim() || room?.floor || 'Area'
  const roomName = room?.name || roomId

  useEffect(() => {
    let cancelled = false
    if (!enabled || !classificationArtifact) {
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setCsv('')
      return () => {
        cancelled = true
      }
    }

    const request = pipelineApiClient
      .getScanArtifactText(areaName, roomName, 'segment_classifications.csv')
      .catch((error) => {
        if (jobId) {
          return pipelineApiClient.getArtifactText(jobId, 'segment_classifications.csv')
        }
        throw error
      })

    void request
      .then((csv) => {
        if (!cancelled) {
          setCsv(csv)
        }
      })
      .catch(() => {
        if (!cancelled) {
          setCsv('')
        }
      })

    return () => {
      cancelled = true
    }
  }, [areaName, artifactRevision, classificationArtifact, enabled, jobId, roomName])

  return csv
}

function useRevitReviewQueue(roomId: string) {
  const { artifactRevision, backendJobIdsByRoom } = useStudioState()
  const [queue, setQueue] = useState<RevitReviewQueueResponse | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const jobId = backendJobIdsByRoom[roomId]

  useEffect(() => {
    let cancelled = false
    if (!jobId) {
      void Promise.resolve().then(() => {
        if (!cancelled) {
          setQueue(null)
          setError(null)
        }
      })
      return () => {
        cancelled = true
      }
    }

    setLoading(true)
    void pipelineApiClient.getReviewQueue(jobId)
      .then((response) => {
        if (!cancelled) {
          setQueue(response)
          setError(null)
        }
      })
      .catch((reason: unknown) => {
        if (!cancelled) {
          setQueue(null)
          setError(reason instanceof Error ? reason.message : 'Could not load Revit review queue')
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false)
        }
      })

    return () => {
      cancelled = true
    }
  }, [artifactRevision, jobId])

  return { queue, loading, error }
}

function useClassificationColorLegend(roomId: string, mode: ViewerMode) {
  const csv = useClassificationCsv(roomId, mode === 'classified')
  return csv ? parseClassificationColorLegend(csv) : []
}

export function useInspectorViewModel(roomId: string) {
  const { artifactsByRoom, artifactRevision, folders, rooms, source } = useStudioState()
  const backendArtifacts = artifactsByRoom[roomId]
  const [fallbackArtifacts, setFallbackArtifacts] = useState<PipelineArtifact[]>([])
  const [integrationSummary, setIntegrationSummary] = useState<IntegrationEvidenceSummary | null>(null)
  const [preflightDiagnostic, setPreflightDiagnostic] = useState<PreflightDiagnostic | null>(null)
  const [revitPreview, setRevitPreview] = useState<RevitExecutionPreviewSummary | null>(null)
  const room = rooms.find((entry) => entry.id === roomId)
  const folder = folders.find((entry) => entry.id === room?.folderId)
  const areaName = folder?.name.trim() || room?.floor || 'Area'
  const roomName = room?.name || roomId
  const suppressFallback = source.hasRawUpload(roomId) || room?.status === 'uploaded' || room?.status === 'processing'
  const classificationArtifact = backendArtifacts?.find((artifact) => artifact.kind === 'segment_classifications.csv')
  const preflightArtifact = backendArtifacts?.find((artifact) => artifact.kind === 'preflight_json')
  const classificationJobId = classificationArtifact ? artifactJobId(classificationArtifact) : null
  const preflightJobId = preflightArtifact ? artifactJobId(preflightArtifact) : null

  useEffect(() => {
    if (backendArtifacts?.length || suppressFallback) {
      // eslint-disable-next-line react-hooks/set-state-in-effect
      if (suppressFallback) {
        setFallbackArtifacts([])
      }
      return
    }

    void studioDataProvider.getArtifacts().then(setFallbackArtifacts)
  }, [artifactRevision, backendArtifacts, suppressFallback])

  useEffect(() => {
    let cancelled = false
    if (!classificationArtifact) {
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setIntegrationSummary(null)
      return () => {
        cancelled = true
      }
    }

    const request = pipelineApiClient
      .getScanArtifactText(areaName, roomName, 'segment_classifications.csv')
      .catch((error) => {
        if (classificationJobId) {
          return pipelineApiClient.getArtifactText(classificationJobId, 'segment_classifications.csv')
        }
        throw error
      })

    void request
      .then((csv) => {
        if (!cancelled) {
          setIntegrationSummary(parseIntegrationEvidenceSummary(csv))
        }
      })
      .catch(() => {
        if (!cancelled) {
          setIntegrationSummary(null)
        }
      })

    return () => {
      cancelled = true
    }
  }, [areaName, artifactRevision, classificationArtifact, classificationJobId, roomName])

  useEffect(() => {
    let cancelled = false
    if (!preflightArtifact) {
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setPreflightDiagnostic(null)
      return () => {
        cancelled = true
      }
    }

    const request = pipelineApiClient
      .getScanArtifactText(areaName, roomName, 'preflight_json')
      .catch((error) => {
        if (preflightJobId) {
          return pipelineApiClient.getArtifactText(preflightJobId, 'preflight_json')
        }
        throw error
      })

    void request
      .then((json) => {
        if (!cancelled) {
          setPreflightDiagnostic(parsePreflightDiagnostic(json))
        }
      })
      .catch(() => {
        if (!cancelled) {
          setPreflightDiagnostic(null)
        }
      })

    return () => {
      cancelled = true
    }
  }, [areaName, artifactRevision, preflightArtifact, preflightJobId, roomName])

  useEffect(() => {
    let cancelled = false
    void pipelineApiClient
      .getScanArtifactText(areaName, roomName, 'revit_execution_preview.json')
      .then((json) => {
        if (!cancelled) {
          setRevitPreview(parseRevitExecutionPreviewSummary(json))
        }
      })
      .catch(() => {
        if (!cancelled) {
          setRevitPreview(null)
        }
      })

    return () => {
      cancelled = true
    }
  }, [areaName, artifactRevision, roomName])

  return {
    artifacts: backendArtifacts?.length ? backendArtifacts : suppressFallback ? [] : fallbackArtifacts,
    integrationSummary,
    preflightDiagnostic,
    revitPreview,
  }
}

export function useViewerViewModel(mode: ViewerMode, workspace = false) {
  const params = useParams()
  const navigate = useNavigate()
  const { folders, rooms, uploadRaw, addActivity, beginProcessing } = useStudioState()
  const roomId = params.roomId ?? rooms[0]?.id ?? ''
  const room = rooms.find((entry) => entry.id === roomId)
  const folder = folders.find((entry) => entry.id === room?.folderId)
  const pointCloud = usePointCloudViewModel(roomId, mode)
  const colorLegend = useClassificationColorLegend(roomId, mode)

  // Redirect to import if no rooms exist
  useEffect(() => {
    if (!roomId && !workspace) {
      navigate('/import', { replace: true })
    }
  }, [navigate, roomId, workspace])

  const acceptUpload = (file: File | undefined) => {
    if (!validXyzFile(file)) {
      addActivity('Only .xyz or .txt files can be previewed locally in v1', 'warning')
      return
    }
    const nextRoomId = uploadRaw(roomId ?? '__new__', file, room?.folderId)
    navigate(`/workspace/${nextRoomId}`)
  }

  const dropFile = (event: DragEvent) => {
    event.preventDefault()
    acceptUpload(event.dataTransfer.files[0])
  }

  const startProcess = (directives?: ProcessingDirectives) => {
    if (roomId) {
      beginProcessing(roomId, directives)
      navigate(`/processing/${roomId}`)
    }
  }

  return {
    roomId: roomId ?? '',
    room,
    workspace,
    mode,
    ...pointCloud,
    title: workspace ? 'Multi-Room Workspace' : roomLabel(room),
    subtitle: workspace
      ? `${folder ? `${folder.name} / ` : ''}${roomLabel(room)}`
      : `${mode.toUpperCase()} POINT CLOUD PREVIEW`,
    headingEyebrow: workspace ? 'PROJECT WORKSPACE' : 'POINT CLOUD VIEWER',
    headingTitle: workspace
      ? `${folder ? `${folder.name} / ` : ''}${roomLabel(room)} / ${mode} preview`
      : `${folder ? `${folder.name} / ` : ''}${roomLabel(room)} / ${mode} preview`,
    colorLegend,
    acceptUpload,
    dropFile,
    startProcess,
  }
}

export function useImportViewModel() {
  const navigate = useNavigate()
  const { folders, uploadRaw, addActivity, uploadForPreview } = useStudioState()
  const [folderId, setFolderId] = useState(folders[0]?.id ?? 'existing-conditions')
  const [importedRoomId, setImportedRoomId] = useState('')
  const [fileName, setFileName] = useState('')
  const [importedFormat, setImportedFormat] = useState<ImportFormatOption>('auto')
  const [previewing, setPreviewing] = useState(false)

  const acceptFile = (file: File | undefined) => {
    if (!validBackendUploadFile(file)) {
      addActivity('Select an XYZ, TXT, or E57 source file', 'warning')
      return
    }

    const nextFormat = detectImportFormat(file)
    const nextRoomId = uploadRaw('__new__', file, folderId)
    setImportedRoomId(nextRoomId)
    setFileName(file.name)
    setImportedFormat(nextFormat)

    if (nextFormat === 'e57') {
      addActivity('E57 source assigned. Click Preview to convert and view.', 'info')
    }
  }

  const dropFile = (event: DragEvent) => {
    event.preventDefault()
    acceptFile(event.dataTransfer.files[0])
  }

  const previewRawScan = async () => {
    if (importedRoomId) {
      if (importedFormat === 'e57') {
        setPreviewing(true)
        await uploadForPreview(importedRoomId)
        await new Promise((resolve) => window.setTimeout(resolve, 100))
        setPreviewing(false)
      }
      navigate(`/workspace/${importedRoomId}`)
    }
  }

  return {
    folders,
    folderId,
    setFolderId,
    fileName,
    importedFormat,
    fileAccept: '.xyz,.txt,.e57',
    acceptFile,
    dropFile,
    previewRawScan,
    previewDisabled: !importedRoomId || previewing,
    previewing,
  }
}

export function useProcessingViewModel() {
  const { roomId = 'room-101' } = useParams()
  const navigate = useNavigate()
  const {
    rooms,
    beginProcessing,
    completeProcessing,
    pipelineJobs,
    backendJobIdsByRoom,
    folders,
  } = useStudioState()
  const room = rooms.find((entry) => entry.id === roomId)
  const folder = folders.find((entry) => entry.id === room?.folderId)
  const pointCloud = usePointCloudViewModel(roomId, 'raw')
  const job = pipelineJobs[roomId]
  const [progress, setProgress] = useState(18)
  const [artifactRandLaStatus, setArtifactRandLaStatus] = useState<RandLaStatus>()
  const [artifactRandLaDetail, setArtifactRandLaDetail] = useState<string>()

  useEffect(() => {
    if (job?.status !== 'complete') {
      beginProcessing(roomId)
    }
    const timer = window.setInterval(() => setProgress((value) => Math.min(value + 7, 86)), 950)
    return () => window.clearInterval(timer)
  }, [beginProcessing, job?.status, roomId])

  useEffect(() => {
    const backendJobId = backendJobIdsByRoom[roomId]
    const shouldReconcile =
      job?.status === 'complete' &&
      (!job.randLaStatus || job.randLaStatus === 'pending' || job.randLaStatus === 'running')
    if (!shouldReconcile) {
      return
    }

    const areaName = folder?.name.trim() || room?.floor || 'Area'
    const roomName = room?.name ?? roomId
    let cancelled = false
    void pipelineApiClient.getScanArtifactText(areaName, roomName, 'ai_revit_review.json')
      .catch(() => {
        if (!backendJobId) throw new Error('No backend job is available for artifact fallback.')
        return pipelineApiClient.getArtifactText(backendJobId, 'ai_revit_review.json')
      })
      .then((artifactJson) => {
        if (cancelled) return
        const outcome = randLaOutcomeFromReviewArtifact(artifactJson)
        if (outcome) {
          setArtifactRandLaStatus(outcome.status)
          setArtifactRandLaDetail(outcome.detail)
        }
      })
      .catch(() => {
        // Keep the milestone unknown when no authoritative review artifact exists.
      })

    return () => {
      cancelled = true
    }
  }, [
    backendJobIdsByRoom,
    folder?.name,
    job?.randLaStatus,
    job?.status,
    room?.floor,
    room?.name,
    roomId,
  ])

  const complete = () => {
    if (job?.status !== 'complete') {
      return
    }

    completeProcessing(roomId)
    navigate(`/viewer/segmented/${roomId}`)
  }

  return {
    roomId,
    room,
    progress: job?.progress ?? progress,
    stage: job?.stage ?? 'Semantic candidate generation',
    randLaStatus: artifactRandLaStatus ?? job?.randLaStatus,
    randLaDetail: artifactRandLaDetail ?? job?.randLaDetail,
    complete,
    completeDisabled: job?.status !== 'complete',
    ...pointCloud,
  }
}

export function useReviewViewModel() {
  const { roomId: paramRoomId } = useParams()
  const { rooms, artifactsByRoom, reviewedPlansByRoom, processingDirectivesByRoom, backendJobIdsByRoom, saveReviewDecisions, addActivity } = useStudioState()
  const navigate = useNavigate()
  const hasRooms = rooms.length > 0
  // Use roomId from params if provided, otherwise fall back to auto-selection
  const roomId =
    paramRoomId ??
    rooms.find((room) => room.status === 'review')?.id ??
    rooms.find((room) =>
      artifactsByRoom[room.id]?.some((artifact) => artifact.kind === 'semantic_candidates.xyz'),
    )?.id ??
    rooms.find((room) => room.status === 'processed')?.id ??
    rooms[0]?.id

  // Redirect to import if no rooms exist
  useEffect(() => {
    if (!hasRooms) {
      navigate('/import', { replace: true })
    }
  }, [hasRooms, navigate])

  const room = rooms.find((entry) => entry.id === roomId)
  const pointCloud = usePointCloudViewModel(roomId ?? '', 'classified')
  const classificationCsv = useClassificationCsv(paramRoomId ?? roomId ?? '', true)
  const normalizedReview = useRevitReviewQueue(roomId ?? '')
  const directives = processingDirectivesByRoom[roomId ?? ''] ?? { originalInstruction: '', excludedElements: [], isFullScene: true }
  const excludedSegmentIndexes = classificationCsv
    ? excludedSegmentIndexesFromClassificationCsv(classificationCsv, directives.excludedElements)
    : new Set<number>()
  const colorLegend = classificationCsv ? parseClassificationColorLegend(classificationCsv) : []
  const reviewItems = classificationCsv
    ? parseClassificationReviewItems(classificationCsv, classificationReviewConfidenceThreshold, directives.excludedElements)
    : []
  const filteredCloud = filterPointCloudByExcludedSegments(pointCloud.cloud, excludedSegmentIndexes)
  const reviewedPlan = reviewedPlansByRoom[roomId ?? '']
  const reviewedDrawPlanArtifactPath = artifactsByRoom[roomId ?? '']?.find((artifact) =>
    artifact.kind === 'normalized_room_shell_plan_reviewed.json' &&
    isReviewedRevitDrawPlanPath(artifact.path),
  )?.path
  const reviewedDrawPlanPath = isReviewedRevitDrawPlanPath(reviewedPlan?.reviewed_normalized_room_shell_plan_path)
    ? reviewedPlan.reviewed_normalized_room_shell_plan_path
    : reviewedDrawPlanArtifactPath

  const recordManualClassification = (segmentIndex: number, label: string) => {
    addActivity(`Segment ${segmentIndex} manually re-classified as ${label}`, 'success')
  }

  return {
    roomId,
    room,
    colorLegend,
    reviewItems,
    reviewQueue: normalizedReview.queue,
    reviewQueueLoading: normalizedReview.loading,
    reviewQueueError: normalizedReview.error,
    reviewThreshold: classificationReviewConfidenceThreshold,
    reviewedPlan,
    reviewedDrawPlanPath: reviewedDrawPlanPath ?? '',
    backendJobId: backendJobIdsByRoom[roomId ?? ''] ?? '',
    saveReviewDecisions,
    addActivity,
    recordManualClassification,
    ...pointCloud,
    cloud: filteredCloud,
  }
}

export function useMappingViewModel() {
  const [mappings, setMappings] = useState<RevitMapping[]>([])
  const { addActivity } = useStudioState()

  useEffect(() => {
    void studioDataProvider.getMappings().then(setMappings)
  }, [])

  const savePreset = () => addActivity('Mapping preset saved locally', 'success')

  return { mappings, savePreset }
}

export function useExportViewModel() {
  const [readiness, setReadiness] = useState<ExportReadiness | null>(null)
  const [prepared, setPrepared] = useState(false)
  const [exporting, setExporting] = useState(false)
  const { addActivity, artifactsByRoom, backendJobIdsByRoom, rooms } = useStudioState()

  useEffect(() => {
    void studioDataProvider.getExportReadiness().then(setReadiness)
  }, [])

  const exportTarget = rooms
    .map((room) => ({
      room,
      jobId: backendJobIdsByRoom[room.id],
      hasIfc: artifactsByRoom[room.id]?.some(
        (artifact) => artifact.kind === 'building.ifc' && artifact.state === 'available',
      ),
      hasHandoff: artifactsByRoom[room.id]?.some(
        (artifact) => artifact.kind === 'bim_handoff.json' && artifact.state === 'available',
      ),
    }))
    .find((entry) => entry.jobId && entry.hasIfc)

  const prepare = async () => {
    if (!exportTarget) {
      addActivity('Run backend processing first; no IFC artifact is available yet', 'warning')
      return
    }

    setExporting(true)
    try {
      const blob = await pipelineApiClient.getArtifactBlob(exportTarget.jobId, 'building.ifc')
      const url = URL.createObjectURL(blob)
      const link = document.createElement('a')
      link.href = url
      link.download = `${exportTarget.room.name.toLowerCase().replace(/[^a-z0-9]+/g, '-')}-building.ifc`
      document.body.append(link)
      link.click()
      link.remove()
      URL.revokeObjectURL(url)
      setPrepared(true)
      addActivity(`IFC export downloaded for ${exportTarget.room.name}`, 'success')
    } catch (error) {
      addActivity(
        `IFC export download failed: ${error instanceof Error ? error.message : 'unknown error'}`,
        'warning',
      )
    } finally {
      setExporting(false)
    }
  }

  return {
    readiness,
    prepared,
    exporting,
    ifcAvailable: Boolean(exportTarget),
    exportRoomName: exportTarget?.room.name,
    handoffAvailable: Boolean(exportTarget?.hasHandoff),
    prepare,
  }
}

export function useBridgeViewModel() {
  const [connected, setConnected] = useState(false)
  const { addActivity } = useStudioState()

  const toggle = () => {
    setConnected((value) => !value)
    addActivity('Bridge control changed in visual mock only', 'info')
  }

  return { connected, toggle }
}
