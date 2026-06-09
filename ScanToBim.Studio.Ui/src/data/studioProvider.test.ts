import { describe, expect, it } from 'vitest'
import { MockStudioDataProvider } from './studioProvider.ts'

describe('MockStudioDataProvider', () => {
  it('exposes mappings without backend access', async () => {
    const provider = new MockStudioDataProvider()
    const mappings = await provider.getMappings()

    expect(mappings.map((mapping) => mapping.label)).toContain('HvacCandidate')
    expect(mappings.map((mapping) => mapping.label)).not.toContain('CableTray')
  })

  it('returns empty artifacts array when no room exists', async () => {
    const provider = new MockStudioDataProvider()
    const artifacts = await provider.getArtifacts()
    expect(artifacts).toEqual([])
  })
})
