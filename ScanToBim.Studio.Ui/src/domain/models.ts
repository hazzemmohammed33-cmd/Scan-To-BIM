export type RoomStatus = 'processed' | 'uploaded' | 'processing' | 'review'
export type ViewerMode = 'raw' | 'segmented' | 'classified'
export type PipelineStatus = 'ready' | 'running' | 'review' | 'complete'
export type CandidateStatus = 'Final' | 'ReviewRequired' | 'Candidate'
export type HostServiceState = 'stopped' | 'starting' | 'ready' | 'degraded' | 'failed'
export type DrawState = 'idle' | 'queued' | 'executing' | 'succeeded' | 'rejected' | 'failed'
export type ReviewDecisionState = 'approved' | 'rejected' | 'pending'
export type ElementLabel =
  | 'Wall'
  | 'WallCandidate'
  | 'Floor'
  | 'FloorCandidate'
  | 'Ceiling'
  | 'CeilingCandidate'
  | 'FinishSurface'
  | 'FinishSurfaceCandidate'
  | 'Column'
  | 'Door'
  | 'Window'
  | 'HvacCandidate'
  | 'Clutter'
  | 'ReviewRequired'

export type ArtifactKind =
  | 'filtered_xyz'
  | 'normals_xyz'
  | 'segmented_xyz'
  | 'segment_features_csv'
  | 'segment_classifications.csv'
  | 'semantic_candidates.xyz'
  | 'model_semantic_labels.xyz'
  | 'preflight_json'
  | 'bim_handoff.json'
  | 'ai_revit_review.json'
  | 'ai_revit_action_plan.json'
  | 'normalized_room_shell_plan.json'
  | 'ai_revit_review_reviewed.json'
  | 'ai_revit_action_plan_reviewed.json'
  | 'normalized_room_shell_plan_reviewed.json'
  | 'reviewed_action_plan'
  | 'revit_execution_preview.json'
  | 'revit_execution_preview_reviewed.json'
  | 'revit_execution_result.json'
  | 'building.ifc'

export interface StudioProject {
  id: string
  name: string
  location: string
  coordinateSystem: string
  inputFormats: string[]
}

export interface RoomScan {
  id: string
  name: string
  floor: string
  folderId: string
  status: RoomStatus
  source: string
  points: number | null
  confidence: number | null
}

export interface ScanFolder {
  id: string
  name: string
  expanded: boolean
}

export interface PipelineArtifact {
  id: string
  roomId: string
  kind: ArtifactKind
  state: 'available' | 'pending' | 'mock'
  identity?: string
  path?: string
}

export interface PipelineJob {
  roomId: string
  status: PipelineStatus
  stage: string
  progress: number
  randLaStatus?: 'pending' | 'running' | 'succeeded' | 'failed' | 'skipped'
  randLaDetail?: string
}

export interface ProcessingDirectives {
  originalInstruction: string
  excludedElements: string[]
  isFullScene: boolean
  preferredPlanningModel?: string
}

export interface HostServiceStatus {
  service: 'pipeline_api' | 'ollama_revit_sidecar'
  endpoint: string
  state: HostServiceState
  detail: string
}

export interface ReviewedActionPlanReference {
  jobId: string
  sourcePlanKind: ArtifactKind
  sourcePlanIdentity: string
  reviewedPlanPath: string
  reviewedPlanIdentity: string
  executionPreviewPath: string
  unresolvedRequiredCount: number
  drawEligible: boolean
}

export interface RevitReviewDecision {
  source_id?: string
  action_id?: string
  decision: 'approve' | 'reject' | 'reclassify' | 'ignore'
  state?: ReviewDecisionState
  new_label?: string
  confidence_override?: number
  reason?: string
}

export interface RevitReviewRequest {
  schema_version: '1.0'
  room_id: string
  source_action_plan_path?: string
  source_review_handoff_path?: string
  source_plan_kind?: ArtifactKind
  source_plan_identity?: string
  decisions: RevitReviewDecision[]
}

export interface RevitReviewResponse {
  schema_version: '1.0'
  status: 'reviewed_action_plan_ready'
  job_id: string
  reviewed_action_plan_path: string
  reviewed_action_plan_identity: string
  reviewed_review_handoff_path: string
  reviewed_normalized_room_shell_plan_path: string
  reviewed_execution_preview_path: string
  counts: {
    approved: number
    rejected: number
    reclassified: number
    remaining_review: number
    draw_ready: boolean
  }
  unresolved_required_count: number
  draw_eligible: boolean
  warnings: string[]
}

export interface RevitReviewQueueItem {
  action_id: string
  action: string
  source_ids: string[]
  reason: string
  confidence: number
  provenance: string
  approval_state: ReviewDecisionState
  required_for_closure: boolean
}

export interface RevitReviewDiagnostic {
  item_kind: string
  reason: string
  source_ids: string[]
  confidence: number
}

export interface RevitReviewQueueResponse {
  schema_version: '1.0'
  source_plan_kind: 'normalized_room_shell_plan.json'
  source_plan_path: string
  source_plan_identity: string
  pending_count: number
  items: RevitReviewQueueItem[]
  diagnostics: RevitReviewDiagnostic[]
}

export interface RevitChatRequest {
  schema_version: '1.0'
  request_id: string
  source_plan_identity: string
  message: string
}

export interface RevitChatResponse {
  schema_version: '1.0'
  request_id: string
  explanation: string
  reviewed_plan_path: string
  reviewed_plan_identity: string
  execution_preview_path: string
}

export interface HostNotification {
  schema_version: '1.0'
  type: 'host_ready' | 'services_changed' | 'draw_state_changed' | 'document_changed' | 'execution_result' | 'theme_changed'
  request_id?: string
  payload: Record<string, unknown>
}

export interface ColorLegendEntry {
  label: string
  color: [number, number, number]
  count: number
}

export interface ClassificationReviewItem {
  segmentIndex: number
  sourceId: string
  element: string
  label: string
  confidence: number | null
  reason: string
  reviewKind: 'review_required' | 'low_confidence'
}

export interface RevitMapping {
  label: ElementLabel
  revitCategory: string
  ifcEntity: string
  confidence: number
  status: CandidateStatus
}

export interface ExportReadiness {
  coordinateValidation: 'passed' | 'pending'
  issueCount: number
  outputFormat: 'IFC4'
  finalConfidenceThreshold: number
}

export interface BridgePackage {
  packageName: string
  revision: string
  transformsIncluded: boolean
  status: 'visual-mock'
}

export interface StudioDataProvider {
  getProject(): Promise<StudioProject>
  getRooms(): Promise<RoomScan[]>
  getPipelineState(): Promise<PipelineJob>
  getArtifacts(): Promise<PipelineArtifact[]>
  getMappings(): Promise<RevitMapping[]>
  getExportReadiness(): Promise<ExportReadiness>
  getBridgePackage(): Promise<BridgePackage>
}

export interface XyzPointCloud {
  name: string
  positions: Float32Array
  colors: Float32Array
  segmentIds?: Uint32Array
  segments?: XyzSegmentSummary[]
  originalCount: number
  renderedCount: number
  invalidLineCount: number
  hasRgb: boolean
  bounds: {
    min: [number, number, number]
    max: [number, number, number]
  }
}

export interface XyzSegmentSummary {
  segmentIndex: number
  renderedCount: number
  color?: [number, number, number]
  bounds: {
    min: [number, number, number]
    max: [number, number, number]
  }
}

export interface PointCloudPreviewSource {
  loadRaw(roomId: string): Promise<XyzPointCloud | null>
  loadSegmented(roomId: string): Promise<XyzPointCloud | null>
  loadClassified(roomId: string): Promise<XyzPointCloud | null>
}

export interface ReactChatMessage {
  id: string
  role: 'user' | 'assistant' | 'system'
  content: string
}
