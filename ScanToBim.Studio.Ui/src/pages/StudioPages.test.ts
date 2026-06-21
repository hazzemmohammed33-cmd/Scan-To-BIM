import { describe, expect, it } from 'vitest'
import {
  processingStageStatus,
  processingStages,
} from './processingStages.ts'
import { randLaOutcomeFromReviewArtifact } from '../state/randLaStatus.ts'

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
    expect(processingStageStatus(3, 'Segment classification', 73)).toBe('running')
    expect(processingStageStatus(5, 'Preparing Revit review artifacts', 82)).toBe('running')
  })

  it('marks every milestone done when processing completes', () => {
    expect(
      processingStages.map((_, index) =>
        processingStageStatus(index, 'succeeded', 100, index === 3 ? 'succeeded' : undefined),
      ),
    ).toEqual(processingStages.map(() => 'done'))
  })

  it('marks RandLA with a failure even when the overall job completes', () => {
    expect(processingStageStatus(3, 'Artifacts ready', 100, 'failed')).toBe('failed')
    expect(processingStageStatus(4, 'Artifacts ready', 100, 'failed')).toBe('done')
  })

  it('does not show a success check when RandLA was skipped', () => {
    expect(processingStageStatus(3, 'Artifacts ready', 100, 'skipped')).toBe('pending')
  })

  it('does not infer RandLA success from overall progress alone', () => {
    expect(processingStageStatus(3, 'Artifacts ready', 100)).toBe('pending')
  })

  it('confirms RandLA success from the published review artifact', () => {
    expect(randLaOutcomeFromReviewArtifact(JSON.stringify({
      quality_status: {
        learned_inference_degraded: false,
        learned_inference_degraded_reason: null,
      },
    }))).toEqual({
      status: 'succeeded',
      detail: 'RandLA success confirmed from the published review artifact.',
    })
  })

  it('recovers the RandLA failure reason from the published review artifact', () => {
    expect(randLaOutcomeFromReviewArtifact(JSON.stringify({
      quality_status: {
        learned_inference_degraded: true,
        learned_inference_degraded_reason: 'worker returned 409 Conflict',
      },
    }))).toEqual({
      status: 'failed',
      detail: 'worker returned 409 Conflict',
    })
  })
})
