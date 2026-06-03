import type {
  BridgePackage,
  ExportReadiness,
  PipelineArtifact,
  PipelineJob,
  RevitMapping,
  RoomScan,
  ScanFolder,
  StudioDataProvider,
  StudioProject,
} from '../domain/models.ts'

export const demoProject: StudioProject = {
  id: 'studio-demo',
  name: 'Scan-to-BIM Studio',
  location: 'North Tower / Level 01',
  coordinateSystem: 'Local survey origin',
  inputFormats: ['XYZ', 'TXT', 'E57 (adapter pending)', 'LAS/LAZ (adapter pending)'],
}

export const demoFolders: ScanFolder[] = [
  { id: 'existing-conditions', name: 'Existing Conditions', expanded: true },
  { id: 'coordination-review', name: 'Coordination Review', expanded: true },
]

export const demoRooms: RoomScan[] = [
  {
    id: 'hallway-1',
    name: 'hallway_1',
    floor: 'Level 01',
    folderId: 'existing-conditions',
    status: 'processed',
    source: 'hallway_1.xyz',
    points: 12000,
    confidence: 0.93,
  },
  {
    id: 'conference-room-1',
    name: 'conferenceRoom_1',
    floor: 'Level 01',
    folderId: 'existing-conditions',
    status: 'uploaded',
    source: 'conferenceRoom_1.xyz',
    points: null,
    confidence: null,
  },
  {
    id: 'office-3',
    name: 'office_3',
    floor: 'Level 01',
    folderId: 'coordination-review',
    status: 'processing',
    source: 'office_3.xyz',
    points: null,
    confidence: null,
  },
  {
    id: 'copy-room-1',
    name: 'copyRoom_1',
    floor: 'Level 01',
    folderId: 'coordination-review',
    status: 'review',
    source: 'copyRoom_1.xyz',
    points: 9840,
    confidence: 0.71,
  },
]

const mappings: RevitMapping[] = [
  { label: 'Wall', revitCategory: 'Walls', ifcEntity: 'IfcWall', confidence: 0.95, status: 'Final' },
  { label: 'Floor', revitCategory: 'Floors', ifcEntity: 'IfcSlab', confidence: 0.94, status: 'Final' },
  { label: 'Ceiling', revitCategory: 'Ceilings', ifcEntity: 'IfcCovering', confidence: 0.88, status: 'Final' },
  { label: 'Column', revitCategory: 'Structural Columns', ifcEntity: 'IfcColumn', confidence: 0.81, status: 'ReviewRequired' },
  { label: 'Door', revitCategory: 'Doors', ifcEntity: 'IfcDoor', confidence: 0.78, status: 'ReviewRequired' },
  { label: 'Window', revitCategory: 'Windows', ifcEntity: 'IfcWindow', confidence: 0.84, status: 'Candidate' },
  { label: 'HvacCandidate', revitCategory: 'Mechanical Equipment', ifcEntity: 'IfcDistributionElement', confidence: 0.67, status: 'ReviewRequired' },
]

const artifacts = (roomId: string): PipelineArtifact[] => [
  { id: `${roomId}-filtered`, roomId, kind: 'filtered_xyz', state: 'available' },
  { id: `${roomId}-normals`, roomId, kind: 'normals_xyz', state: 'available' },
  { id: `${roomId}-segmented`, roomId, kind: 'segmented_xyz', state: 'available' },
  { id: `${roomId}-features`, roomId, kind: 'segment_features_csv', state: 'available' },
  { id: `${roomId}-classes`, roomId, kind: 'segment_classifications.csv', state: 'mock' },
  { id: `${roomId}-semantic`, roomId, kind: 'semantic_candidates.xyz', state: 'mock' },
  { id: `${roomId}-handoff`, roomId, kind: 'bim_handoff.json', state: 'pending' },
  { id: `${roomId}-ifc`, roomId, kind: 'building.ifc', state: 'pending' },
]

const clone = <T,>(value: T): T => structuredClone(value)

export class MockStudioDataProvider implements StudioDataProvider {
  async getProject() {
    return clone(demoProject)
  }

  async getRooms() {
    return clone(demoRooms)
  }

  async getPipelineState(roomId: string) {
    const room = demoRooms.find((entry) => entry.id === roomId)
    const job: PipelineJob = {
      roomId,
      status: room?.status === 'processing' ? 'running' : room?.status === 'review' ? 'review' : 'complete',
      stage: room?.status === 'processing' ? 'Region growing' : 'Semantic classification',
      progress: room?.status === 'processing' ? 46 : 100,
    }
    return job
  }

  async getArtifacts(roomId: string) {
    return clone(artifacts(roomId))
  }

  async getMappings() {
    return clone(mappings)
  }

  async getExportReadiness() {
    const readiness: ExportReadiness = {
      coordinateValidation: 'passed',
      issueCount: 3,
      outputFormat: 'IFC4',
      finalConfidenceThreshold: 0.85,
    }
    return readiness
  }

  async getBridgePackage() {
    const bridge: BridgePackage = {
      packageName: 'north-tower_level-01_handoff.json',
      revision: 'R03',
      transformsIncluded: true,
      status: 'visual-mock',
    }
    return bridge
  }
}

export const mockStudioDataProvider = new MockStudioDataProvider()
