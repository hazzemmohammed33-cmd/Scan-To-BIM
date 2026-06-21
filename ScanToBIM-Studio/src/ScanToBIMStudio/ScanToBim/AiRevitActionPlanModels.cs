using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class AiRevitActionPlan
    {
        [JsonPropertyName("schema_version")]
        public string SchemaVersion { get; set; } = string.Empty;

        [JsonPropertyName("artifact_type")]
        public string ArtifactType { get; set; } = string.Empty;

        [JsonPropertyName("message_to_user")]
        public string MessageToUser { get; set; } = string.Empty;

        [JsonPropertyName("needs_user_confirmation")]
        public bool NeedsUserConfirmation { get; set; }

        [JsonPropertyName("coordinate_status")]
        public CoordinateStatus CoordinateStatus { get; set; } = new CoordinateStatus();

        [JsonPropertyName("source_action_plan")]
        public string? SourceActionPlan { get; set; }

        [JsonPropertyName("source_action_plan_identity")]
        public string? SourceActionPlanIdentity { get; set; }

        [JsonPropertyName("source_review_handoff")]
        public string? SourceReviewHandoff { get; set; }

        [JsonPropertyName("source_review_handoff_identity")]
        public string? SourceReviewHandoffIdentity { get; set; }

        [JsonPropertyName("room_id")]
        public string? RoomId { get; set; }

        [JsonPropertyName("effective_tolerances")]
        public TopologyTolerances EffectiveTolerances { get; set; } =
            new TopologyTolerances();

        [JsonPropertyName("dominant_surfaces")]
        public DominantSurfacePair DominantSurfaces { get; set; } =
            new DominantSurfacePair();

        [JsonPropertyName("footprint")]
        public RoomFootprint Footprint { get; set; } = new RoomFootprint();

        [JsonPropertyName("review_items")]
        public List<TopologyReviewItem> ReviewItems { get; set; } =
            new List<TopologyReviewItem>();

        [JsonPropertyName("diagnostics")]
        public List<TopologyReviewItem> Diagnostics { get; set; } =
            new List<TopologyReviewItem>();

        [JsonPropertyName("consolidations")]
        public List<ConsolidationRecord> Consolidations { get; set; } =
            new List<ConsolidationRecord>();

        [JsonPropertyName("warnings")]
        public List<object> Warnings { get; set; } = new List<object>();

        [JsonPropertyName("actions")]
        public List<AiRevitAction> Actions { get; set; } = new List<AiRevitAction>();

        [JsonPropertyName("canonical_actions")]
        public List<AiRevitAction> CanonicalActions { get; set; } = new List<AiRevitAction>();

        [JsonPropertyName("superseded_actions")]
        public List<SupersededActionRecord> SupersededActions { get; set; } =
            new List<SupersededActionRecord>();

        [JsonPropertyName("continuity_groups")]
        public List<ContinuityGroupRecord> ContinuityGroups { get; set; } =
            new List<ContinuityGroupRecord>();

        [JsonPropertyName("hosted_dependency_remaps")]
        public List<HostedDependencyRemap> HostedDependencyRemaps { get; set; } =
            new List<HostedDependencyRemap>();

        [JsonIgnore]
        public bool IsNormalizedRoomShell =>
            string.Equals(
                ArtifactType,
                "normalized_room_shell_plan",
                StringComparison.Ordinal);

        [JsonIgnore]
        public bool IsContinuityResolvedPlan =>
            string.Equals(
                ArtifactType,
                "continuity_resolved_plan",
                StringComparison.Ordinal);

        public static AiRevitActionPlan Load(string path)
        {
            string json = File.ReadAllText(path);
            AiRevitActionPlan? plan = JsonSerializer.Deserialize<AiRevitActionPlan>(
                json,
                JsonOptions);
            return plan ?? throw new InvalidDataException("Action plan JSON was empty.");
        }

        public void Save(string path)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }

        internal static JsonSerializerOptions JsonOptions { get; } =
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                WriteIndented = true
            };
    }

    public sealed class AiRevitAction
    {
        [JsonPropertyName("action_id")]
        public string ActionId { get; set; } = string.Empty;

        [JsonPropertyName("action")]
        public string Action { get; set; } = string.Empty;

        [JsonPropertyName("source_ids")]
        public List<string> SourceIds { get; set; } = new List<string>();

        [JsonPropertyName("canonical_action_id")]
        public string? CanonicalActionId { get; set; }

        [JsonPropertyName("superseded_action_ids")]
        public List<string> SupersededActionIds { get; set; } =
            new List<string>();

        [JsonPropertyName("confidence")]
        public double Confidence { get; set; }

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;

        [JsonPropertyName("parameters")]
        public AiRevitParameters Parameters { get; set; } = new AiRevitParameters();
    }

    public sealed class AiRevitParameters
    {
        [JsonPropertyName("candidate_id")]
        public string? CandidateId { get; set; }

        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("rule_status")]
        public string? RuleStatus { get; set; }

        [JsonPropertyName("revit")]
        public RevitTarget Revit { get; set; } = new RevitTarget();

        [JsonPropertyName("geometry_for_revit")]
        public RevitGeometry Geometry { get; set; } = new RevitGeometry();

        [JsonPropertyName("projection")]
        public ProjectionPolicy Projection { get; set; } = new ProjectionPolicy();

        [JsonPropertyName("inference")]
        public InferenceStatus Inference { get; set; } = new InferenceStatus();

        [JsonPropertyName("coordinate_status")]
        public CoordinateStatus CoordinateStatus { get; set; } = new CoordinateStatus();

        [JsonPropertyName("host_key")]
        public string? HostKey { get; set; }

        [JsonPropertyName("provenance")]
        public string? Provenance { get; set; }

        [JsonPropertyName("required_for_closure")]
        public bool RequiredForClosure { get; set; }

        [JsonPropertyName("approval")]
        public InferenceApproval Approval { get; set; } = new InferenceApproval();

        [JsonPropertyName("observed_geometry")]
        public List<JsonElement> ObservedGeometry { get; set; } = new List<JsonElement>();

        [JsonPropertyName("opening")]
        public OpeningGeometry Opening { get; set; } = new OpeningGeometry();

        [JsonPropertyName("opening_action_id")]
        public string? OpeningActionId { get; set; }

        [JsonPropertyName("family_category")]
        public string? FamilyCategory { get; set; }

        [JsonPropertyName("requested_family")]
        public string? RequestedFamily { get; set; }

        [JsonPropertyName("requested_type")]
        public string? RequestedType { get; set; }

        [JsonPropertyName("execution_state")]
        public string? ExecutionState { get; set; }

        [JsonPropertyName("realization")]
        public string? Realization { get; set; }

        [JsonPropertyName("family_match")]
        public FamilyMatchDecision FamilyMatch { get; set; } =
            new FamilyMatchDecision();

        [JsonPropertyName("fallback")]
        public OpeningFallbackPolicy Fallback { get; set; } =
            new OpeningFallbackPolicy();
    }

    public sealed class RevitTarget
    {
        [JsonPropertyName("target_category")]
        public string? TargetCategory { get; set; }

        [JsonPropertyName("target_type")]
        public string? TargetType { get; set; }

        [JsonPropertyName("level")]
        public string? Level { get; set; }

        [JsonPropertyName("base_offset_m")]
        public double BaseOffsetM { get; set; }
    }

    public sealed class RevitGeometry
    {
        [JsonPropertyName("kind")]
        public string? Kind { get; set; }

        [JsonPropertyName("centerline")]
        public List<List<double>> Centerline { get; set; } = new List<List<double>>();

        [JsonPropertyName("location_line")]
        public string? LocationLine { get; set; }

        [JsonPropertyName("observed_face")]
        public string? ObservedFace { get; set; }

        [JsonPropertyName("interior_face_normal")]
        public List<double> InteriorFaceNormal { get; set; } =
            new List<double>();

        [JsonPropertyName("profile_bounds")]
        public ProfileBounds? ProfileBounds { get; set; }

        [JsonPropertyName("elevation_m")]
        public double? ElevationM { get; set; }

        [JsonPropertyName("height_m")]
        public double? HeightM { get; set; }

        [JsonPropertyName("thickness_m")]
        public double? ThicknessM { get; set; }

        [JsonPropertyName("center")]
        public List<double> Center { get; set; } = new List<double>();

        [JsonPropertyName("base_elevation_m")]
        public double? BaseElevationM { get; set; }

        [JsonPropertyName("top_elevation_m")]
        public double? TopElevationM { get; set; }

        [JsonPropertyName("estimated_section_m")]
        public List<double> EstimatedSectionM { get; set; } =
            new List<double>();

        [JsonPropertyName("rounded_section_m")]
        public List<double> RoundedSectionM { get; set; } =
            new List<double>();

        [JsonPropertyName("section_depth_inferred")]
        public bool SectionDepthInferred { get; set; }

        [JsonPropertyName("observed_soffit_elevation_m")]
        public double? ObservedSoffitElevationM { get; set; }

        [JsonPropertyName("footprint_bounds")]
        public ProfileBounds? FootprintBounds { get; set; }
    }

    public sealed class ProfileBounds
    {
        [JsonPropertyName("min")]
        public List<double> Min { get; set; } = new List<double>();

        [JsonPropertyName("max")]
        public List<double> Max { get; set; } = new List<double>();
    }

    public sealed class ProjectionPolicy
    {
        [JsonPropertyName("mode")]
        public string? Mode { get; set; }
    }

    public sealed class InferenceStatus
    {
        [JsonPropertyName("has_inferred_geometry")]
        public bool HasInferredGeometry { get; set; }

        [JsonPropertyName("inferred_geometry_allowed")]
        public bool InferredGeometryAllowed { get; set; }
    }

    public sealed class CoordinateStatus
    {
        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("source")]
        public string? Source { get; set; }

        [JsonPropertyName("source_kind")]
        public string? SourceKind { get; set; }

        [JsonPropertyName("source_metadata")]
        public string? SourceMetadata { get; set; }

        [JsonPropertyName("local_to_project")]
        public List<double> LocalToProject { get; set; } = new List<double>();

        [JsonPropertyName("matrix_identity")]
        public string? MatrixIdentity { get; set; }

        [JsonPropertyName("allow_local_placement_for_demo")]
        public bool AllowLocalPlacementForDemo { get; set; }
    }

    public sealed class InferenceApproval
    {
        [JsonPropertyName("required")]
        public bool Required { get; set; }

        [JsonPropertyName("state")]
        public string State { get; set; } = "approved";
    }

    public sealed class OpeningGeometry
    {
        [JsonPropertyName("kind")]
        public string? Kind { get; set; }

        [JsonPropertyName("center_parameter")]
        public double? CenterParameter { get; set; }

        [JsonPropertyName("width_m")]
        public double? WidthM { get; set; }

        [JsonPropertyName("height_m")]
        public double? HeightM { get; set; }

        [JsonPropertyName("base_or_sill_m")]
        public double? BaseOrSillM { get; set; }

        [JsonPropertyName("corner_points")]
        public List<List<double>> CornerPoints { get; set; } =
            new List<List<double>>();

        [JsonPropertyName("realization")]
        public string? Realization { get; set; }

        [JsonPropertyName("estimated_width_m")]
        public double? EstimatedWidthM { get; set; }

        [JsonPropertyName("estimated_height_m")]
        public double? EstimatedHeightM { get; set; }

        [JsonPropertyName("estimated_sill_m")]
        public double? EstimatedSillM { get; set; }

        [JsonPropertyName("rounded_width_m")]
        public double? RoundedWidthM { get; set; }

        [JsonPropertyName("rounded_height_m")]
        public double? RoundedHeightM { get; set; }
    }

    public sealed class FamilyMatchDecision
    {
        [JsonPropertyName("mode")]
        public string? Mode { get; set; }

        [JsonPropertyName("estimated_width_m")]
        public double? EstimatedWidthM { get; set; }

        [JsonPropertyName("estimated_height_m")]
        public double? EstimatedHeightM { get; set; }

        [JsonPropertyName("estimated_sill_m")]
        public double? EstimatedSillM { get; set; }

        [JsonPropertyName("selected_family")]
        public string? SelectedFamily { get; set; }

        [JsonPropertyName("selected_type")]
        public string? SelectedType { get; set; }

        [JsonPropertyName("selected_width_m")]
        public double? SelectedWidthM { get; set; }

        [JsonPropertyName("selected_height_m")]
        public double? SelectedHeightM { get; set; }

        [JsonPropertyName("match_score")]
        public double? MatchScore { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }

        [JsonPropertyName("estimated_dimensions_m")]
        public List<double> EstimatedDimensionsM { get; set; } =
            new List<double>();

        [JsonPropertyName("rounded_target_dimensions_m")]
        public List<double> RoundedTargetDimensionsM { get; set; } =
            new List<double>();

        [JsonPropertyName("actual_dimensions_m")]
        public List<double> ActualDimensionsM { get; set; } =
            new List<double>();

        [JsonPropertyName("dimension_parameter_names")]
        public List<string> DimensionParameterNames { get; set; } =
            new List<string>();

        [JsonPropertyName("generated_type_name")]
        public string? GeneratedTypeName { get; set; }

                [JsonPropertyName("preferred_family_name_contains")]
        public string? PreferredFamilyNameContains { get; set; }

        [JsonPropertyName("preferred_family_file_path")]
        public string? PreferredFamilyFilePath { get; set; }
        [JsonPropertyName("realization")]
        public string? Realization { get; set; }

        [JsonPropertyName("verification_tolerance_m")]
        public double? VerificationToleranceM { get; set; }

        [JsonPropertyName("maximum_allowed_height_m")]
        public double? MaximumAllowedHeightM { get; set; }

        [JsonPropertyName("head_clearance_m")]
        public double? HeadClearanceM { get; set; }

        [JsonPropertyName("height_constraint_status")]
        public string? HeightConstraintStatus { get; set; }

        [JsonPropertyName("height_constraint_source_ids")]
        public List<string> HeightConstraintSourceIds { get; set; } =
            new List<string>();

        [JsonPropertyName("failure_code")]
        public string? FailureCode { get; set; }

        [JsonPropertyName("failure_reason")]
        public string? FailureReason { get; set; }
    }

    public sealed class OpeningFallbackPolicy
    {
        [JsonPropertyName("allow_raw_opening")]
        public bool AllowRawOpening { get; set; }

        [JsonPropertyName("raw_opening_approved")]
        public bool RawOpeningApproved { get; set; }

        [JsonPropertyName("authorized_by_candidate_approval")]
        public bool AuthorizedByCandidateApproval { get; set; }
    }

    public sealed class TopologyTolerances
    {
        [JsonPropertyName("closure_m")]
        public double ClosureM { get; set; }

        [JsonPropertyName("vertical_bound_m")]
        public double VerticalBoundM { get; set; }

        [JsonPropertyName("orthogonality_deg")]
        public double OrthogonalityDeg { get; set; }

        [JsonPropertyName("side_assignment_m")]
        public double SideAssignmentM { get; set; }

        [JsonPropertyName("minimum_wall_span_m")]
        public double MinimumWallSpanM { get; set; }

        [JsonPropertyName("opening_host_m")]
        public double OpeningHostM { get; set; }

        [JsonPropertyName("opening_corner_clearance_m")]
        public double OpeningCornerClearanceM { get; set; }

        [JsonPropertyName("opening_overlap_m")]
        public double OpeningOverlapM { get; set; }

        [JsonPropertyName("column_grouping_distance_m")]
        public double ColumnGroupingDistanceM { get; set; }

        [JsonPropertyName("column_vertical_overlap_ratio")]
        public double ColumnVerticalOverlapRatio { get; set; }

        [JsonPropertyName("window_rounding_m")]
        public double WindowRoundingM { get; set; }

        [JsonPropertyName("window_sill_rounding_m")]
        public double WindowSillRoundingM { get; set; }

        [JsonPropertyName("window_preferred_sill_m")]
        public double WindowPreferredSillM { get; set; }

        [JsonPropertyName("window_preferred_height_m")]
        public double WindowPreferredHeightM { get; set; }

        [JsonPropertyName("window_min_sill_m")]
        public double WindowMinSillM { get; set; }

        [JsonPropertyName("window_max_sill_m")]
        public double WindowMaxSillM { get; set; }

        [JsonPropertyName("window_head_clearance_m")]
        public double WindowHeadClearanceM { get; set; }

        [JsonPropertyName("door_rounding_m")]
        public double DoorRoundingM { get; set; }

        [JsonPropertyName("door_frame_width_allowance_m")]
        public double DoorFrameWidthAllowanceM { get; set; }

        [JsonPropertyName("door_beam_head_clearance_m")]
        public double DoorBeamHeadClearanceM { get; set; }

        [JsonPropertyName("door_beam_plan_clearance_m")]
        public double DoorBeamPlanClearanceM { get; set; }

        [JsonPropertyName("structural_section_rounding_m")]
        public double StructuralSectionRoundingM { get; set; }

        [JsonPropertyName("beam_unobserved_depth_m")]
        public double BeamUnobservedDepthM { get; set; }

        [JsonPropertyName("type_dimension_verify_m")]
        public double TypeDimensionVerifyM { get; set; }

        [JsonPropertyName("element_consolidation_overlap_m")]
        public double ElementConsolidationOverlapM { get; set; }

        [JsonPropertyName("relationship_face_snap_m")]
        public double RelationshipFaceSnapM { get; set; }

        [JsonPropertyName("relationship_min_overlap_m")]
        public double RelationshipMinOverlapM { get; set; }
    }

    public sealed class DominantSurfacePair
    {
        [JsonPropertyName("floor_elevation_m")]
        public double FloorElevationM { get; set; }

        [JsonPropertyName("ceiling_elevation_m")]
        public double CeilingElevationM { get; set; }

        [JsonPropertyName("resolved_level")]
        public string? ResolvedLevel { get; set; }

        [JsonPropertyName("resolved_level_elevation_m")]
        public double ResolvedLevelElevationM { get; set; }

        [JsonPropertyName("height_m")]
        public double HeightM { get; set; }
    }

    public sealed class RoomFootprint
    {
        [JsonPropertyName("kind")]
        public string? Kind { get; set; }

        [JsonPropertyName("corners")]
        public List<List<double>> Corners { get; set; } = new List<List<double>>();

        [JsonPropertyName("sides")]
        public List<string> Sides { get; set; } = new List<string>();

        [JsonPropertyName("closure_gap_m")]
        public double ClosureGapM { get; set; }

        [JsonPropertyName("orthogonality_error_deg")]
        public double OrthogonalityErrorDeg { get; set; }

        [JsonPropertyName("status")]
        public string? Status { get; set; }
    }

    public sealed class TopologyReviewItem
    {
        [JsonPropertyName("action_id")]
        public string ActionId { get; set; } = string.Empty;

        [JsonPropertyName("item_kind")]
        public string ItemKind { get; set; } = string.Empty;

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;

        [JsonPropertyName("source_ids")]
        public List<string> SourceIds { get; set; } = new List<string>();

        [JsonPropertyName("confidence")]
        public double Confidence { get; set; }

        [JsonPropertyName("provenance")]
        public string? Provenance { get; set; }

        [JsonPropertyName("host_key")]
        public string? HostKey { get; set; }

        [JsonPropertyName("approval")]
        public InferenceApproval Approval { get; set; } = new InferenceApproval();
    }

    public sealed class ConsolidationRecord
    {
        [JsonPropertyName("canonical_action_id")]
        public string CanonicalActionId { get; set; } = string.Empty;

        [JsonPropertyName("source_action_ids")]
        public List<string> SourceActionIds { get; set; } = new List<string>();

        [JsonPropertyName("superseded_action_ids")]
        public List<string> SupersededActionIds { get; set; } =
            new List<string>();

        [JsonPropertyName("merged_source_ids")]
        public List<string> MergedSourceIds { get; set; } = new List<string>();

        [JsonPropertyName("rule")]
        public string Rule { get; set; } = string.Empty;

        [JsonPropertyName("overlap_metric")]
        public double? OverlapMetric { get; set; }

        [JsonPropertyName("effective_overlap_tolerance_m")]
        public double EffectiveOverlapToleranceM { get; set; }
    }

    public sealed class SupersededActionRecord
    {
        [JsonPropertyName("superseded_action_id")]
        public string SupersededActionId { get; set; } = string.Empty;

        [JsonPropertyName("canonical_action_id")]
        public string CanonicalActionId { get; set; } = string.Empty;

        [JsonPropertyName("source_candidate_id")]
        public string SourceCandidateId { get; set; } = string.Empty;

        [JsonPropertyName("source_room_id")]
        public string SourceRoomId { get; set; } = string.Empty;

        [JsonPropertyName("source_ids")]
        public List<string> SourceIds { get; set; } = new List<string>();

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;
    }

    public sealed class ContinuityGroupRecord
    {
        [JsonPropertyName("group_id")]
        public string GroupId { get; set; } = string.Empty;

        [JsonPropertyName("category")]
        public string Category { get; set; } = string.Empty;

        [JsonPropertyName("member_candidate_ids")]
        public List<string> MemberCandidateIds { get; set; } = new List<string>();

        [JsonPropertyName("rooms_involved")]
        public List<string> RoomsInvolved { get; set; } = new List<string>();

        [JsonPropertyName("merge_status")]
        public string MergeStatus { get; set; } = string.Empty;

        [JsonPropertyName("merge_rationale")]
        public string MergeRationale { get; set; } = string.Empty;
    }

    public sealed class HostedDependencyRemap
    {
        [JsonPropertyName("dependent_action_id")]
        public string DependentActionId { get; set; } = string.Empty;

        [JsonPropertyName("original_host_action_id")]
        public string OriginalHostActionId { get; set; } = string.Empty;

        [JsonPropertyName("canonical_host_action_id")]
        public string CanonicalHostActionId { get; set; } = string.Empty;

        [JsonPropertyName("status")]
        public string Status { get; set; } = string.Empty;

        [JsonPropertyName("reason")]
        public string Reason { get; set; } = string.Empty;
    }
}


