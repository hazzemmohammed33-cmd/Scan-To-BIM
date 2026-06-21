export type RandLaStatus = 'pending' | 'running' | 'succeeded' | 'failed' | 'skipped'

export interface RandLaArtifactOutcome {
  status: Extract<RandLaStatus, 'succeeded' | 'failed'>
  detail: string
}

export function randLaOutcomeFromReviewArtifact(json: string): RandLaArtifactOutcome | null {
  try {
    const artifact = JSON.parse(json) as {
      quality_status?: {
        learned_inference_degraded?: boolean
        learned_inference_degraded_reason?: string | null
      }
    }
    const quality = artifact.quality_status
    if (typeof quality?.learned_inference_degraded !== 'boolean') {
      return null
    }

    if (quality.learned_inference_degraded) {
      return {
        status: 'failed',
        detail: quality.learned_inference_degraded_reason
          || 'RandLA did not return usable evidence; geometry fallback was used.',
      }
    }

    return {
      status: 'succeeded',
      detail: 'RandLA success confirmed from the published review artifact.',
    }
  } catch {
    return null
  }
}
