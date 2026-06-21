import type {
  ArtifactKind,
  ProcessingDirectives,
  RevitReviewQueueResponse,
  RevitReviewRequest,
  RevitReviewResponse,
} from '../domain/models.ts'

export const defaultPipelineApiBaseUrl = 'http://localhost:5055'
const defaultApiKey = 'dev-local-key'

export type PipelineApiJobStatus = 'queued' | 'running' | 'succeeded' | 'failed'

export interface PipelineApiJobCreated {
  id: string
  status: PipelineApiJobStatus
  outputDirectory: string
  uploadedFilePath?: string
}

export interface PipelineApiJobStatusResponse {
   id: string
   status: PipelineApiJobStatus
   stage?: string
   progressPercent?: number
   progressStage?: string
   failureCode?: string
   createdBy: string
   inputFilePath: string
   outputDirectory: string
   createdAtUtc: string
   startedAtUtc: string | null
   completedAtUtc: string | null
   errorMessage: string | null
   randLaStatus?: 'pending' | 'running' | 'succeeded' | 'failed' | 'skipped'
   randLaDetail?: string
   artifactCount: number
 }

export interface PipelineApiArtifactRecord {
  kind: string
  path: string
  sizeBytes: number | null
  identity?: string | null
}

export interface PipelineJobUploadOptions {
  runSegmentClassification?: boolean
  writeFeatureCsv?: boolean
  force?: boolean
  inputFormat?: 'auto' | 'xyz' | 'txt' | 'e57'
  areaName?: string
  roomName?: string
  classificationMode?: 'integration' | 'geometry' | 'model'
  exportMode?: 'ifc' | 'revit' | 'both'
  projectContextPath?: string
  normalK?: number
  segmentK?: number
  segmentAngleDegrees?: number
  segmentMinSize?: number
  curvatureThreshold?: number
  segmentPlaneBoundary?: boolean
  segmentPlaneOffsetThreshold?: number
  scanQualityThresholdsPath?: string
  randLaEndpoint?: string
  randLaRequestTimeoutSeconds?: number
  randLaMinCoverage?: number
  randLaMinVote?: number
  randLaMinConfidence?: number
  processingDirectives?: ProcessingDirectives
  previewOnly?: boolean
}

function trimTrailingSlash(value: string) {
  return value.replace(/\/+$/, '')
}

function readConfigValue(name: string, fallback: string) {
  const envValue = (import.meta.env as Record<string, string | undefined>)[name]
  if (envValue && envValue.trim()) {
    return envValue.trim()
  }

  try {
    const localValue = window.localStorage.getItem(name)
    if (localValue && localValue.trim()) {
      return localValue.trim()
    }
  } catch {
    // localStorage can be unavailable in restricted WebView profiles.
  }

  return fallback
}

export function configuredPipelineApiBaseUrl() {
  return trimTrailingSlash(readConfigValue('VITE_SCAN_TO_BIM_API_BASE_URL', defaultPipelineApiBaseUrl))
}

export function configuredPipelineApiKey() {
  return readConfigValue('VITE_SCAN_TO_BIM_API_KEY', defaultApiKey)
}

export function toKnownArtifactKind(kind: string): ArtifactKind | null {
  const normalized = kind.toLowerCase()
  const knownKinds: ArtifactKind[] = [
    'filtered_xyz',
    'normals_xyz',
    'segmented_xyz',
    'segment_features_csv',
    'segment_classifications.csv',
    'semantic_candidates.xyz',
    'model_semantic_labels.xyz',
    'preflight_json',
    'bim_handoff.json',
    'ai_revit_review.json',
    'ai_revit_action_plan.json',
    'normalized_room_shell_plan.json',
    'ai_revit_review_reviewed.json',
    'ai_revit_action_plan_reviewed.json',
    'normalized_room_shell_plan_reviewed.json',
    'reviewed_action_plan',
    'revit_execution_preview.json',
    'revit_execution_preview_reviewed.json',
    'revit_execution_result.json',
    'building.ifc',
  ]
  return knownKinds.find((entry) => entry === normalized) ?? null
}

export class PipelineApiClient {
  private baseUrl: string
  private readonly apiKey: string

  constructor(baseUrl = configuredPipelineApiBaseUrl(), apiKey = configuredPipelineApiKey()) {
    this.baseUrl = baseUrl
    this.apiKey = apiKey
  }

  get endpoint() {
    return this.baseUrl
  }

  configureBaseUrl(baseUrl: string) {
    const normalized = trimTrailingSlash(baseUrl.trim())
    if (normalized) {
      this.baseUrl = normalized
      try {
        window.localStorage.setItem('VITE_SCAN_TO_BIM_API_BASE_URL', normalized)
      } catch {
        // Runtime host configuration is best-effort in restricted WebView profiles.
      }
    }
  }

  async healthReady(signal?: AbortSignal) {
    const response = await fetch(`${this.baseUrl}/health/ready`, { signal })
    return response.ok
  }

  async createUploadJob(file: File, options: PipelineJobUploadOptions = {}) {
    const form = new FormData()
    form.append('file', file)
    form.append('RunSegmentClassification', String(options.runSegmentClassification ?? true))
    form.append('WriteFeatureCsv', String(options.writeFeatureCsv ?? true))
    form.append('Force', String(options.force ?? true))
    form.append('ClassificationMode', options.classificationMode ?? 'integration')
    form.append('ExportMode', options.exportMode ?? 'revit')
    form.append('NormalK', String(options.normalK ?? 14))
    form.append('SegmentK', String(options.segmentK ?? 18))
    form.append('SegmentAngleDegrees', String(options.segmentAngleDegrees ?? 2))
    form.append('SegmentMinSize', String(options.segmentMinSize ?? 30))
    form.append('CurvatureThreshold', String(options.curvatureThreshold ?? 0.03))
    form.append('SegmentPlaneBoundary', String(options.segmentPlaneBoundary ?? true))
    form.append('SegmentPlaneOffsetThreshold', String(options.segmentPlaneOffsetThreshold ?? 0.03))
    if (options.inputFormat) {
      form.append('InputFormat', options.inputFormat)
    }
    if (options.projectContextPath) {
      form.append('ProjectContextPath', options.projectContextPath)
    }
    if (options.scanQualityThresholdsPath) {
      form.append('ScanQualityThresholdsPath', options.scanQualityThresholdsPath)
    }
    if (options.randLaEndpoint) {
      form.append('RandLaEndpoint', options.randLaEndpoint)
    }
    if (options.randLaRequestTimeoutSeconds !== undefined) {
      form.append('RandLaRequestTimeoutSeconds', String(options.randLaRequestTimeoutSeconds))
    }
    if (options.randLaMinCoverage !== undefined) {
      form.append('RandLaMinCoverage', String(options.randLaMinCoverage))
    }
    if (options.randLaMinVote !== undefined) {
      form.append('RandLaMinVote', String(options.randLaMinVote))
    }
    if (options.randLaMinConfidence !== undefined) {
      form.append('RandLaMinConfidence', String(options.randLaMinConfidence))
    }
    const directives = options.processingDirectives ?? {
      originalInstruction: '',
      excludedElements: [],
      isFullScene: true,
    }
    form.append('UserDirectiveOriginalInstruction', directives.originalInstruction)
    form.append('UserDirectiveExcludedElements', directives.excludedElements.join(','))
    form.append('UserDirectiveIsFullScene', String(directives.isFullScene))
    form.append('UserDirectivePreferredPlanningModel', directives.preferredPlanningModel ?? '')
    form.append('AreaName', options.areaName ?? 'Area')
    form.append('RoomName', options.roomName ?? file.name.replace(/\.(xyz|txt|e57)$/i, ''))
    if (options.previewOnly) {
      form.append('PreviewOnly', 'true')
    }

    const response = await fetch(`${this.baseUrl}/v1/jobs/upload`, {
      method: 'POST',
      headers: this.authHeaders(),
      body: form,
    })
    return this.parseJsonResponse<PipelineApiJobCreated>(response, 'create upload job')
  }

  async getJob(id: string) {
    const response = await fetch(`${this.baseUrl}/v1/jobs/${encodeURIComponent(id)}`, {
      headers: this.authHeaders(),
    })
    return this.parseJsonResponse<PipelineApiJobStatusResponse>(response, 'read job status')
  }

  async getArtifacts(id: string) {
    const response = await fetch(`${this.baseUrl}/v1/jobs/${encodeURIComponent(id)}/artifacts`, {
      headers: this.authHeaders(),
    })
    return this.parseJsonResponse<PipelineApiArtifactRecord[]>(response, 'read job artifacts')
  }

  async getArtifactText(id: string, kind: ArtifactKind) {
    const response = await fetch(
      `${this.baseUrl}/v1/jobs/${encodeURIComponent(id)}/artifacts/${encodeURIComponent(kind)}/content`,
      { headers: this.authHeaders() },
    )
    if (!response.ok) {
      throw new Error(`Could not download artifact ${kind}: ${response.status}`)
    }
    return response.text()
  }

  async getArtifactBlob(id: string, kind: ArtifactKind) {
    const response = await fetch(
      `${this.baseUrl}/v1/jobs/${encodeURIComponent(id)}/artifacts/${encodeURIComponent(kind)}/content`,
      { headers: this.authHeaders() },
    )
    if (!response.ok) {
      throw new Error(`Could not download artifact ${kind}: ${response.status}`)
    }
    return response.blob()
  }

  async confirmReview(id: string, request: RevitReviewRequest) {
    const response = await fetch(`${this.baseUrl}/v1/jobs/${encodeURIComponent(id)}/review/confirm`, {
      method: 'POST',
      headers: {
        ...this.authHeaders(),
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(request),
    })
    return this.parseJsonResponse<RevitReviewResponse>(response, 'save review decisions')
  }

  async getReviewQueue(id: string) {
    const response = await fetch(`${this.baseUrl}/v1/jobs/${encodeURIComponent(id)}/review-queue`, {
      headers: this.authHeaders(),
    })
    if (response.status === 404) {
      return {
        schema_version: '1.0',
        source_plan_kind: 'normalized_room_shell_plan.json',
        source_plan_path: '',
        source_plan_identity: '',
        pending_count: 0,
        items: [],
        diagnostics: [],
      } satisfies RevitReviewQueueResponse
    }
    return this.parseJsonResponse<RevitReviewQueueResponse>(response, 'read Revit review queue')
  }

  async getScanInputText(areaName: string, roomName: string) {
    const query = new URLSearchParams({ areaName, roomName })
    const response = await fetch(`${this.baseUrl}/v1/scan-storage/input?${query.toString()}`, {
      headers: this.authHeaders(),
    })
    if (!response.ok) {
      const body = await response.text()
      throw new Error(`Could not download scan input: ${response.status}${body ? ` ${body}` : ''}`)
    }

    return {
      text: await response.text(),
      sourceName: response.headers.get('X-Scan-Source') ?? `${areaName}/${roomName}/Input`,
    }
  }

  async getScanArtifactText(areaName: string, roomName: string, kind: ArtifactKind) {
    const query = new URLSearchParams({ areaName, roomName, kind })
    const response = await fetch(`${this.baseUrl}/v1/scan-storage/artifact?${query.toString()}`, {
      headers: this.authHeaders(),
    })
    if (!response.ok) {
      const body = await response.text()
      throw new Error(`Could not download scan artifact: ${response.status}${body ? ` ${body}` : ''}`)
    }

    return response.text()
  }

  async deleteScanStorage(areaName: string, roomName: string) {
    const query = new URLSearchParams({ areaName, roomName })
    const response = await fetch(`${this.baseUrl}/v1/scan-storage?${query.toString()}`, {
      method: 'DELETE',
      headers: this.authHeaders(),
    })
    if (!response.ok && response.status !== 404) {
      const body = await response.text()
      throw new Error(`Could not delete scan storage: ${response.status}${body ? ` ${body}` : ''}`)
    }
  }

  async sendAiChatMessage(handoffPath: string, message: string) {
    const response = await fetch('http://127.0.0.1:8765/ai/chat', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ handoff_path: handoffPath, user_instructions: message }),
    })
    if (!response.ok) {
      const body = await response.text()
      throw new Error(`AI chat request failed: ${response.status}${body ? ` ${body}` : ''}`)
    }
    return response.json() as Promise<{
      schema_version: string
      artifact_type: string
      message_to_user: string
      needs_user_confirmation: boolean
      actions: Array<{ action: string; source_ids: string[]; confidence: number; reason: string }>
    }>
  }

  async sendChatMessage(request: {
    message: string
    currentJobId?: string
    currentRoomId?: string
  }) {
    // Try sidecar directly first (for dev mode), then API proxy (for packaged mode)
    const sidecarUrl = 'http://127.0.0.1:8765/ai/chat/stream'
    const apiUrl = `${this.baseUrl}/api/chat/message/stream`
    
    // Try sidecar first
    let response = await fetch(sidecarUrl, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ message: request.message }),
    }).catch(() => null)
    
    // Fall back to API proxy
    if (!response || !response.ok) {
      response = await fetch(apiUrl, {
        method: 'POST',
        headers: {
          ...this.authHeaders(),
          'Content-Type': 'application/json',
        },
        body: JSON.stringify({
          message: request.message,
          session_id: 'studio-session',
          current_job_id: request.currentJobId ?? '',
          current_room_id: request.currentRoomId ?? '',
        }),
      })
    }
    
    if (!response || !response.ok) {
      const status = response?.status ?? 0
      const body = response ? await response.text() : 'No response'
      throw new Error(`Chat request failed: ${status}${body ? ` ${body}` : ''}`)
    }
    
    // Return streaming response for the caller to process
    return response
  }

  private authHeaders() {
    return { 'X-Api-Key': this.apiKey }
  }

  private async parseJsonResponse<T>(response: Response, action: string) {
    if (!response.ok) {
      const body = await response.text()
      throw new Error(`Could not ${action}: ${response.status}${body ? ` ${body}` : ''}`)
    }
    return response.json() as Promise<T>
  }
}

export const pipelineApiClient = new PipelineApiClient()
