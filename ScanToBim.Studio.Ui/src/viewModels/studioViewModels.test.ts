import { describe, expect, it } from 'vitest'
import { parseClassificationColorLegend } from './studioViewModels.ts'

describe('parseClassificationColorLegend', () => {
  it('groups candidate labels into their visual semantic categories', () => {
    const legend = parseClassificationColorLegend([
      'segment_index,label,palette_r,palette_g,palette_b',
      '0,FinishSurface,230,50,45',
      '1,FinishSurfaceCandidate,230,50,45',
      '2,FinishSurfaceCandidate,230,50,45',
      '3,Floor,40,170,85',
      '4,FloorCandidate,40,170,85',
      '5,CeilingCandidate,65,120,255',
      '6,ReviewRequired,255,0,210',
      '7,ReviewRequired,255,190,40',
    ].join('\n'))

    expect(legend).toContainEqual({ label: 'FinishSurface', color: [230, 50, 45], count: 3 })
    expect(legend).toContainEqual({ label: 'Floor', color: [40, 170, 85], count: 2 })
    expect(legend).toContainEqual({ label: 'Ceiling', color: [65, 120, 255], count: 1 })
    expect(legend.filter((entry) => entry.label === 'ReviewRequired')).toHaveLength(2)
    expect(legend.some((entry) => entry.label === 'FinishSurfaceCandidate')).toBe(false)
    expect(legend.some((entry) => entry.label === 'FloorCandidate')).toBe(false)
  })
})
