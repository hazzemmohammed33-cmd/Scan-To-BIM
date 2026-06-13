import { describe, expect, it } from 'vitest'
import { processingStageStatus, processingStages } from './processingStages.ts'

describe('processingStageStatus', () => {
  it('checks off milestones as pipeline progress advances', () => {
    expect(processingStageStatus(0, 'pipeline', 24)).toBe('done')
    expect(processingStageStatus(1, 'pipeline', 24)).toBe('running')
    expect(processingStageStatus(2, 'pipeline', 24)).toBe('pending')
  })

  it('uses an explicit stage name when the backend provides one', () => {
    expect(processingStageStatus(1, 'Preflight', 18)).toBe('running')
    expect(processingStageStatus(0, 'Preflight', 18)).toBe('done')
  })

  it('marks handoff complete while LLM orchestration is running during Revit review', () => {
    expect(processingStageStatus(4, 'revitreview', 92)).toBe('done')
    expect(processingStageStatus(5, 'revitreview', 92)).toBe('running')
    expect(processingStageStatus(6, 'revitreview', 92)).toBe('pending')
    expect(processingStageStatus(7, 'revitreview', 92)).toBe('pending')
  })

  it('maps backend pipeline stage names to the visible milestones', () => {
    expect(processingStageStatus(2, 'Region growing segmentation', 55)).toBe('running')
    expect(processingStageStatus(3, 'Segment classification (optional)', 73)).toBe('running')
    expect(processingStageStatus(5, 'Preparing Revit review artifacts', 82)).toBe('running')
  })

  it('marks every milestone done when processing completes', () => {
    expect(
      processingStages.map((_, index) => processingStageStatus(index, 'succeeded', 100)),
    ).toEqual(processingStages.map(() => 'done'))
  })
})
