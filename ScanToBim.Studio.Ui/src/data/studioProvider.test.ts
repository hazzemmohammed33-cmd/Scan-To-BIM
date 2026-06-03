import { describe, expect, it } from 'vitest'
import { MockStudioDataProvider } from './studioProvider.ts'

describe('MockStudioDataProvider', () => {
  it('exposes current and future artifact contracts without backend access', async () => {
    const provider = new MockStudioDataProvider()
    const artifacts = await provider.getArtifacts('room-101')
    const mappings = await provider.getMappings()

    expect(artifacts.map((artifact) => artifact.kind)).toContain('segmented_xyz')
    expect(artifacts.map((artifact) => artifact.kind)).toContain('semantic_candidates.xyz')
    expect(artifacts.map((artifact) => artifact.kind)).toContain('bim_handoff.json')
    expect(artifacts.map((artifact) => artifact.kind)).toContain('building.ifc')
    expect(mappings.map((mapping) => mapping.label)).toContain('HvacCandidate')
    expect(mappings.map((mapping) => mapping.label)).not.toContain('CableTray')
  })
})
