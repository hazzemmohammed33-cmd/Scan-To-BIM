export type RoomStatus = 'processed' | 'uploaded' | 'processing' | 'review'
export type ViewerMode = 'raw' | 'segmented' | 'classified'
export type PipelineStatus = 'ready' | 'running' | 'review' | 'complete'
export type CandidateStatus = 'Final' | 'ReviewRequired' | 'Candidate'
export type ElementLabel =
  | 'Wall'
  | 'Floor'
  | 'Ceiling'
  | 'Column'
  | 'Door'
  | 'Window'
  | 'HvacCandidate'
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
  | 'revit_execution_preview.json'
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
}

export interface PipelineJob {
  roomId: string
  status: PipelineStatus
  stage: string
  progress: number
}

export interface ColorLegendEntry {
  label: string
  color: [number, number, number]
  count: number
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
  getPipelineState(roomId: string): Promise<PipelineJob>
  getArtifacts(roomId: string): Promise<PipelineArtifact[]>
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
  loadRaw(roomId: string): Promise<XyzPointCloud>
  loadSegmented(roomId: string): Promise<XyzPointCloud | null>
  loadClassified(roomId: string): Promise<XyzPointCloud | null>
}
