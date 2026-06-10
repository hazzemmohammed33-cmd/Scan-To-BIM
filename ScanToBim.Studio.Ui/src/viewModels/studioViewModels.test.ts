import { describe, expect, it } from 'vitest'
import type { XyzPointCloud } from '../domain/models.ts'
import {
  excludedSegmentIndexesFromClassificationCsv,
  filterPointCloudByExcludedSegments,
  parseClassificationColorLegend,
  parseClassificationReviewItems,
  parseIntegrationEvidenceSummary,
  parsePreflightDiagnostic,
  parseRevitExecutionPreviewSummary,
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

    expect(legend).toContainEqual({ label: 'WallCandidate', color: [230, 50, 45], count: 3 })
    expect(legend).toContainEqual({ label: 'Floor', color: [40, 170, 85], count: 2 })
    expect(legend).toContainEqual({ label: 'Ceiling', color: [65, 120, 255], count: 1 })
    expect(legend.filter((entry) => entry.label === 'ReviewRequired')).toHaveLength(2)
    expect(legend.some((entry) => entry.label === 'FinishSurfaceCandidate')).toBe(false)
    expect(legend.some((entry) => entry.label === 'FinishSurface')).toBe(false)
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

describe('parseClassificationReviewItems', () => {
  it('keeps only review-required and low-confidence classifications', () => {
    const items = parseClassificationReviewItems([
      'segment_index,label,source,confidence,decision_tier,fusion_outcome,promotion_status,residual_reason,method_ids,context_evidence,learned_evidence_status,learned_coverage_ratio,learned_winning_vote_ratio,learned_mean_confidence,learned_winning_raw_class_id,learned_winning_raw_class_name,learned_mapped_label,learned_top_competing_classes,geometry_plausibility_status,fallback_reason,randla_label_space,checkpoint_area,checkpoint_snapshot,evidence_summary,palette_r,palette_g,palette_b',
      '0,Wall,randla,0.960000,learned,learned_wall_priority_override,final,,,,accepted,0.900000,0.810000,0.930000,3,wall,Wall,[],plausible,,s3dis13,,,accepted wall,230,50,45',
      '1,ReviewRequired,fusion,0.910000,review,geometry_fallback,review_only,,,,unavailable,,,,,,,,unsupported,host ambiguous,s3dis13,,,review item,255,0,210',
      '2,Door,randla,0.720000,learned,learned_door_priority_override,final,,,,accepted,0.900000,0.810000,0.720000,3,door,Door,[],plausible,,s3dis13,,,weak door,120,80,255',
      '3,Clutter,geometry,0.540000,fallback,geometry_fallback,final,,,,unavailable,,,,,,,,unsupported,low structural value,s3dis13,,,clutter,120,120,120',
      '4,WallCandidate,fusion,0.970000,review,learned_wall_priority_override,review_only,,,,accepted,0.900000,0.810000,0.970000,3,wall,Wall,[],plausible,,s3dis13,,,legacy review metadata but confident,230,50,45',
    ].join('\n'))

    expect(items).toHaveLength(2)
    expect(items[0]).toMatchObject({
      segmentIndex: 1,
      label: 'ReviewRequired',
      reviewKind: 'review_required',
      reason: 'host ambiguous',
    })
    expect(items[1]).toMatchObject({
      segmentIndex: 2,
      label: 'Door',
      reviewKind: 'low_confidence',
      reason: 'Low confidence below 85% threshold',
    })
  })

  it('excludes review items and segments for user-disabled element families', () => {
    const csv = [
      'segment_index,label,source,confidence,decision_tier,fusion_outcome,promotion_status,residual_reason,method_ids,context_evidence,learned_evidence_status,learned_coverage_ratio,learned_winning_vote_ratio,learned_mean_confidence,learned_winning_raw_class_id,learned_winning_raw_class_name,learned_mapped_label,learned_top_competing_classes,geometry_plausibility_status,fallback_reason,randla_label_space,checkpoint_area,checkpoint_snapshot,evidence_summary,palette_r,palette_g,palette_b',
      '5,Column,randla,0.500000,learned,below_learned_threshold,review_only,,,,below_threshold,,,,,,,,unsupported,weak column,s3dis13,,,weak column,180,140,220',
      '6,Beam,randla,0.520000,learned,below_learned_threshold,review_only,,,,below_threshold,,,,,,,,unsupported,weak beam,s3dis13,,,weak beam,245,180,45',
      '7,Door,randla,0.700000,learned,learned_door_priority_override,final,,,,accepted,,,,,,,,plausible,,s3dis13,,,weak door,120,80,255',
    ].join('\n')

    const items = parseClassificationReviewItems(csv, 0.85, ['columns', 'beams'])
    const excluded = excludedSegmentIndexesFromClassificationCsv(csv, ['columns', 'beams'])

    expect(items.map((item) => item.label)).toEqual(['Door'])
    expect([...excluded]).toEqual([5, 6])
  })

  it('filters classified preview points for excluded review segments', () => {
    const cloud: XyzPointCloud = {
      name: 'classified',
      positions: new Float32Array([0, 0, 0, 1, 0, 0, 2, 0, 0]),
      colors: new Float32Array([1, 0, 0, 0, 1, 0, 0, 0, 1]),
      segmentIds: new Uint32Array([5, 6, 7]),
      segments: [
        { segmentIndex: 5, renderedCount: 1, bounds: { min: [0, 0, 0], max: [0, 0, 0] } },
        { segmentIndex: 6, renderedCount: 1, bounds: { min: [1, 0, 0], max: [1, 0, 0] } },
        { segmentIndex: 7, renderedCount: 1, bounds: { min: [2, 0, 0], max: [2, 0, 0] } },
      ],
      originalCount: 3,
      renderedCount: 3,
      invalidLineCount: 0,
      hasRgb: true,
      bounds: { min: [0, 0, 0], max: [2, 0, 0] },
    }

    const filtered = filterPointCloudByExcludedSegments(cloud, new Set([5, 6]))

    expect(filtered?.renderedCount).toBe(1)
    expect(Array.from(filtered?.segmentIds ?? [])).toEqual([7])
    expect(Array.from(filtered?.positions ?? [])).toEqual([2, 0, 0])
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

describe('parseRevitExecutionPreviewSummary', () => {
  it('summarizes current normalized Revit execution preview counts', () => {
    const summary = parseRevitExecutionPreviewSummary(JSON.stringify({
      artifact_type: 'revit_execution_preview',
      counts: {
        would_create_wall: 4,
        would_create_floor: 1,
        would_create_ceiling: 1,
        would_create_opening: 2,
        would_create_column: 3,
        would_create_beam: 2,
        pending_or_rejected_approval: 1,
      },
      projected_actions: [
        {
          action: 'create_wall_opening',
          parameters: {
            opening: { kind: 'door' },
            family_match: { generated_type_name: 'Door 0.9 x 2.1' },
          },
        },
        {
          action: 'create_wall_opening',
          parameters: { opening: { kind: 'window' } },
        },
      ],
      review_actions: [{}],
      deferred_actions: [{}, {}],
      rejections: [{}],
      coordinate_status: { status: 'configured' },
    }))

    expect(summary).toEqual({
      walls: 4,
      floors: 1,
      ceilings: 1,
      doors: 1,
      windows: 1,
      columns: 3,
      beams: 2,
      duplicatedFamilyTypes: 1,
      fallbackOpenings: 2,
      pendingApprovals: 1,
      reviewOnly: 4,
      coordinateStatus: 'configured',
    })
  })
})
