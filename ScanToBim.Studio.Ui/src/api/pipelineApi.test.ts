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
})
