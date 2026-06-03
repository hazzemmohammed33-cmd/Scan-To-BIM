import { describe, expect, it } from 'vitest'
import {
  parseClassificationColorLegend,
  parseIntegrationEvidenceSummary,
  parsePreflightDiagnostic,
} from './studioViewModels.ts'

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

describe('parseIntegrationEvidenceSummary', () => {
  it('separates accepted model beam priority from fallback beam-like evidence', () => {
    const summary = parseIntegrationEvidenceSummary([
      'segment_index,label,source,confidence,decision_tier,fusion_outcome,promotion_status,residual_reason,method_ids,context_evidence,learned_evidence_status,learned_coverage_ratio,learned_winning_vote_ratio,learned_mean_confidence,learned_winning_raw_class_id,learned_winning_raw_class_name,learned_mapped_label,learned_top_competing_classes,geometry_plausibility_status,fallback_reason,randla_label_space,checkpoint_area,checkpoint_snapshot,evidence_summary,palette_r,palette_g,palette_b',
      '0,Beam,randla,0.920000,learned,learned_beam_priority_override,final,,,,accepted,0.900000,0.810000,0.930000,3,beam,Beam,[],plausible,,s3dis13,,,accepted model beam,245,180,45',
      '1,ReviewRequired,fusion,0.550000,review,geometry_structural_without_learned_support,review_only,,,,unavailable,,,,,,,,unsupported,geometry-only beam/column is not supported by accepted RandLA evidence,s3dis13,,,geometry-only structural review,255,140,0',
      '2,ReviewRequired,fusion,0.500000,review,below_learned_threshold,review_only,,,,below_threshold,0.300000,0.400000,0.500000,3,beam,Beam,[],implausible,below learned threshold,s3dis13,,,below threshold beam evidence,255,140,0',
    ].join('\n'))

    expect(summary.totalSegments).toBe(3)
    expect(summary.labelCounts.Beam).toBe(1)
    expect(summary.sourceCounts.randla).toBe(1)
    expect(summary.fusionOutcomeCounts.learned_beam_priority_override).toBe(1)
    expect(summary.acceptedModelPriorityCounts.Beam).toBe(1)
    expect(summary.belowThresholdCounts.Beam).toBe(1)
    expect(summary.beamEvidence.acceptedModelPriority).toBe(1)
    expect(summary.beamEvidence.geometryOnlyReview).toBe(1)
    expect(summary.beamEvidence.belowThreshold).toBe(1)
  })
})

describe('parsePreflightDiagnostic', () => {
  it('extracts density and DOC gate diagnostics', () => {
    const diagnostic = parsePreflightDiagnostic(JSON.stringify({
      schema_version: '1.0',
      pd_pts_per_m3_p10: 23,
      doc_p10: 0.746875,
      passes: {
        pd_p10_above_threshold: false,
        doc_p10_above_threshold: true,
      },
    }))

    expect(diagnostic).toEqual({
      pdPtsPerM3P10: 23,
      pdPtsPerM3P10Min: null,
      pdP10AboveThreshold: false,
      docP10: 0.746875,
      docP10Min: null,
      docP10AboveThreshold: true,
      thresholdProfile: null,
    })
  })
})
