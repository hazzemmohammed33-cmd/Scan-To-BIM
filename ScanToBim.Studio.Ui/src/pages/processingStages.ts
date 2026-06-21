import type { RandLaStatus } from '../state/randLaStatus.ts'

export const processingStages = [
  {
    key: 'preprocessing',
    label: 'Pre-processing',
    completeAt: 24,
    aliases: ['readinputpointcloud', 'densityreduction', 'normalestimation', 'dbscannoiseremoval'],
  },
  {
    key: 'preflight',
    label: 'Preflight',
    completeAt: 36,
    aliases: ['scanqualitypreflight'],
  },
  {
    key: 'segmentation',
    label: 'Geometric Segmentation',
    completeAt: 56,
    aliases: ['regiongrowingsegmentation', 'pcafeaturepreparation'],
  },
  {
    key: 'classification',
    label: 'RandLA Classification',
    completeAt: 76,
    aliases: ['segmentclassification'],
  },
  {
    key: 'handoff',
    label: 'Handoff to LLM',
    completeAt: 84,
    aliases: ['bimexportandairevitreviewhandoff'],
  },
  {
    key: 'orchestration',
    label: 'LLM Orchestration Layer',
    completeAt: 90,
    aliases: ['preparingrevitreviewartifacts'],
  },
  {
    key: 'validation',
    label: 'Validation and Hydration Layer',
    completeAt: 96,
    aliases: ['publishingartifacts'],
  },
  {
    key: 'artifacts',
    label: 'Artifact Production',
    completeAt: 100,
    aliases: ['artifactsready'],
  },
] as const

export type ProcessingStageStatus = 'done' | 'running' | 'pending' | 'failed'

export function processingStageStatus(
  index: number,
  stage: string,
  progress: number,
  randLaStatus?: RandLaStatus,
): ProcessingStageStatus {
  const normalizedStage = stage.toLowerCase().replace(/[\s_-]+/g, '')

  if (processingStages[index].key === 'classification') {
    if (randLaStatus === 'failed') return 'failed'
    if (randLaStatus === 'running') return 'running'
    if (randLaStatus === 'succeeded') return 'done'
    if (randLaStatus === 'skipped') return 'pending'
    return normalizedStage.includes('segmentclassification') ? 'running' : 'pending'
  }

  const matchedStageIndex = processingStages.findIndex(({ key, label, aliases }) =>
    normalizedStage.includes(key) ||
    normalizedStage.includes(label.toLowerCase().replace(/[\s_-]+/g, '')) ||
    aliases.some((alias) => normalizedStage.includes(alias)),
  )

  if (
    progress >= 100 ||
    normalizedStage.includes('succeeded') ||
    normalizedStage.includes('artifactsready')
  ) {
    return 'done'
  }

  if (normalizedStage.includes('revitreview')) {
    if (index <= 4) return 'done'
    if (index === 5) return 'running'
    return 'pending'
  }

  if (matchedStageIndex >= 0) {
    if (index < matchedStageIndex) return 'done'
    if (index === matchedStageIndex) return 'running'
    return 'pending'
  }

  if (progress >= processingStages[index].completeAt) return 'done'
  const previousCompleteAt = index === 0 ? 0 : processingStages[index - 1].completeAt
  if (progress >= previousCompleteAt) return 'running'
  return 'pending'
}
