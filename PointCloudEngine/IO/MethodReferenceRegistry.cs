using System;
using System.Collections.Generic;
using System.Linq;

namespace PointCloudEngine.IO
{
    public static class MethodReferenceRegistry
    {
        private static readonly HashSet<string> KnownIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "io.e57_input",
            "io.recap_rcp_rcs_link",
            "clean.statistical_outlier",
            "clean.radius_outlier",
            "clean.conditional_passthrough",
            "downsample.voxel_grid",
            "segment.adaptive_region_growing",
            "features.pca_normals",
            "features.color_rgb_intensity",
            "features.multiscale_curvature_roughness",
            "classify.structural_context_pass",
            "classify.coplanar_structural_assembly",
            "classify.mixed_orientation_split",
            "classify.column_context_pass",
            "classify.post_beam_wall_recovery",
            "classify.hvac_wall_clearance",
            "classify.beam_span_ceiling_context",
            "classify.opening_color_depth_review",
            "classify.window_instance_consolidation",
            "layout.z_band_quality",
            "layout.cloud2bim_slab_detection",
            "layout.cloud2bim_storey_split",
            "layout.plane_surface_fit",
            "layout.wall_vertical_distribution",
            "layout.cloud2bim_wall_contours",
            "layout.iterative_ransac_lines",
            "layout.cloud2bim_zone_boundaries",
            "layout.opening_gap_candidates",
            "registration.icp_refinement",
            "registration.image_feature_matching",
            "mep.pipe_cylinder_fit",
            "mep.normal_region_growing_pipe",
            "mep.pipe_run_similarity_joints",
            "mep.axis_tracing_connections",
            "mep.centerline_component_rules",
            "mep.cross_section_slice_fit",
            "mep.duct_obb_fit",
            "mep.endpoint_elbow_rules",
            "mep.external_semantic_hint_transfer",
            "mep.model_based_object_finding_deferred",
            "bim.rule_mapping",
            "bim.dynamo_revit_reconstruction",
            "bim.ifc_revit_handoff"
        };

        public static IReadOnlySet<string> KnownMethodIds => KnownIds;

        public static bool Contains(string methodId) => KnownIds.Contains(methodId);

        public static IReadOnlyList<string> FindUnknown(IEnumerable<string> methodIds)
        {
            ArgumentNullException.ThrowIfNull(methodIds);
            return methodIds
                .Where(methodId => string.IsNullOrWhiteSpace(methodId) || !KnownIds.Contains(methodId))
                .ToArray();
        }
    }
}
