import { afterEach, describe, expect, it, vi } from 'vitest'
import { PipelineApiClient, toKnownArtifactKind } from './pipelineApi.ts'

afterEach(() => {
  vi.restoreAllMocks()
})

describe('PipelineApiClient', () => {
  it('maps backend artifact kinds to UI artifact contracts', () => {
    expect(toKnownArtifactKind('segmented_xyz')).toBe('segmented_xyz')
    expect(toKnownArtifactKind('semantic_candidates.xyz')).toBe('semantic_candidates.xyz')
    expect(toKnownArtifactKind('segment_classifications.csv')).toBe('segment_classifications.csv')
    expect(toKnownArtifactKind('building.ifc')).toBe('building.ifc')
    expect(toKnownArtifactKind('ai_revit_review.json')).toBe('ai_revit_review.json')
    expect(toKnownArtifactKind('revit_execution_preview.json')).toBe('revit_execution_preview.json')
    expect(toKnownArtifactKind('unknown_artifact')).toBeNull()
  })

  it('downloads artifact text through the authenticated content endpoint', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response('0 0 0 255 0 0', { status: 200 }),
    )
    const client = new PipelineApiClient('http://localhost:5055', 'test-key')

    await expect(client.getArtifactText('job-1', 'segmented_xyz')).resolves.toContain('255')

    expect(fetchSpy).toHaveBeenCalledWith(
      'http://localhost:5055/v1/jobs/job-1/artifacts/segmented_xyz/content',
      { headers: { 'X-Api-Key': 'test-key' } },
    )
  })

  it('downloads binary artifacts through the authenticated content endpoint', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      new Response('ISO-10303-21;', { status: 200 }),
    )
    const client = new PipelineApiClient('http://localhost:5055', 'test-key')

    const blob = await client.getArtifactBlob('job-1', 'building.ifc')

    await expect(blob.text()).resolves.toContain('ISO-10303-21')
    expect(fetchSpy).toHaveBeenCalledWith(
      'http://localhost:5055/v1/jobs/job-1/artifacts/building.ifc/content',
      { headers: { 'X-Api-Key': 'test-key' } },
    )
  })

  it('submits explicit integrated-mode upload options', async () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch').mockResolvedValue(
      Response.json({ id: 'job-1', status: 'queued', outputDirectory: '.tmp/Area/Room/IntegratedMode' }, { status: 202 }),
    )
    const client = new PipelineApiClient('http://localhost:5055', 'test-key')
    const file = new File(['0 0 0 255 255 255'], 'room.txt', { type: 'text/plain' })

    await client.createUploadJob(file, {
      runSegmentClassification: true,
      writeFeatureCsv: true,
      force: true,
      inputFormat: 'txt',
      areaName: 'Area',
      roomName: 'Room',
      classificationMode: 'integration',
      exportMode: 'revit',
      projectContextPath: 'config/project_context.json',
      normalK: 14,
      segmentK: 18,
      segmentAngleDegrees: 2,
      segmentMinSize: 30,
      curvatureThreshold: 0.03,
      segmentPlaneBoundary: true,
      segmentPlaneOffsetThreshold: 0.03,
      scanQualityThresholdsPath: 'config/scan_quality_thresholds_evaluation.yaml',
      randLaEndpoint: 'http://127.0.0.1:8002/predict_randla',
      randLaRequestTimeoutSeconds: 300,
      randLaMinCoverage: 0.5,
      randLaMinVote: 0.65,
      randLaMinConfidence: 0.6,
      processingDirectives: {
        originalInstruction: 'Do not draw structural elements',
        excludedElements: ['columns', 'beams'],
        isFullScene: false,
        preferredPlanningModel: 'qwen3:1.7b',
      },
    })

    const [, init] = fetchSpy.mock.calls[0]
    const body = init?.body as FormData

    expect(body.get('ClassificationMode')).toBe('integration')
    expect(body.get('Force')).toBe('true')
    expect(body.get('InputFormat')).toBe('txt')
    expect(body.get('ExportMode')).toBe('revit')
    expect(body.get('ProjectContextPath')).toBe('config/project_context.json')
    expect(body.get('NormalK')).toBe('14')
    expect(body.get('SegmentK')).toBe('18')
    expect(body.get('SegmentAngleDegrees')).toBe('2')
    expect(body.get('SegmentMinSize')).toBe('30')
    expect(body.get('CurvatureThreshold')).toBe('0.03')
    expect(body.get('SegmentPlaneBoundary')).toBe('true')
    expect(body.get('SegmentPlaneOffsetThreshold')).toBe('0.03')
    expect(body.get('ScanQualityThresholdsPath')).toBe('config/scan_quality_thresholds_evaluation.yaml')
    expect(body.get('RandLaEndpoint')).toBe('http://127.0.0.1:8002/predict_randla')
    expect(body.get('RandLaRequestTimeoutSeconds')).toBe('300')
    expect(body.get('RandLaMinCoverage')).toBe('0.5')
    expect(body.get('RandLaMinVote')).toBe('0.65')
    expect(body.get('RandLaMinConfidence')).toBe('0.6')
    expect(body.get('UserDirectiveOriginalInstruction')).toBe('Do not draw structural elements')
    expect(body.get('UserDirectiveExcludedElements')).toBe('columns,beams')
    expect(body.get('UserDirectiveIsFullScene')).toBe('false')
    expect(body.get('UserDirectivePreferredPlanningModel')).toBe('qwen3:1.7b')
    expect(fetchSpy).toHaveBeenCalledWith(
      'http://localhost:5055/v1/jobs/upload',
      expect.objectContaining({ method: 'POST', headers: { 'X-Api-Key': 'test-key' } }),
    )
  })
})
