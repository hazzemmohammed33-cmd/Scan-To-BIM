import type {
  BridgePackage,
  ExportReadiness,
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

// No demo rooms - viewport starts empty until user uploads point cloud
export const demoRooms: RoomScan[] = []

const mappings: RevitMapping[] = [
  { label: 'Wall', revitCategory: 'Walls', ifcEntity: 'IfcWall', confidence: 0.95, status: 'Final' },
  { label: 'Floor', revitCategory: 'Floors', ifcEntity: 'IfcSlab', confidence: 0.94, status: 'Final' },
  { label: 'Ceiling', revitCategory: 'Ceilings', ifcEntity: 'IfcCovering', confidence: 0.88, status: 'Final' },
  { label: 'Column', revitCategory: 'Structural Columns', ifcEntity: 'IfcColumn', confidence: 0.81, status: 'ReviewRequired' },
  { label: 'Door', revitCategory: 'Doors', ifcEntity: 'IfcDoor', confidence: 0.78, status: 'ReviewRequired' },
  { label: 'Window', revitCategory: 'Windows', ifcEntity: 'IfcWindow', confidence: 0.84, status: 'Candidate' },
  { label: 'HvacCandidate', revitCategory: 'Mechanical Equipment', ifcEntity: 'IfcDistributionElement', confidence: 0.67, status: 'ReviewRequired' },
]

const clone = <T,>(value: T): T => structuredClone(value)

export class MockStudioDataProvider implements StudioDataProvider {
  async getProject() {
    return clone(demoProject)
  }

  async getRooms() {
    return clone(demoRooms)
  }

  async getPipelineState() {
    const job: PipelineJob = {
      roomId: '',
      status: 'ready',
      stage: 'Awaiting input',
      progress: 0,
    }
    return job
  }

  async getArtifacts() {
    return []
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
