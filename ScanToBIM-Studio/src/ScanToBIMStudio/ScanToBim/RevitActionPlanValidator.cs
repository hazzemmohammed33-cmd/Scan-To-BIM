namespace ScanToBIMStudio.ScanToBim
{
    public sealed class ActionPlanValidationResult
    {
        public List<string> Errors { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
        public bool IsValid => Errors.Count == 0;
    }

    public sealed class RevitActionPlanValidator
    {
        private static readonly HashSet<string> AllowedActions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "create_wall",
                "create_floor",
                "create_ceiling",
                "create_wall_opening",
                "create_column",
                "create_beam",
                "place_hosted_family",
                "merge_wall_fragments",
                "review",
                "ignore"
            };

        public ActionPlanValidationResult Validate(AiRevitActionPlan plan)
        {
            var result = new ActionPlanValidationResult();
            if (plan.SchemaVersion.Length == 0)
            {
                result.Errors.Add("schema_version is required.");
            }
            if (!string.Equals(plan.ArtifactType, "ai_revit_action_plan", StringComparison.Ordinal) &&
                !string.Equals(plan.ArtifactType, "normalized_room_shell_plan", StringComparison.Ordinal) &&
                !string.Equals(plan.ArtifactType, "continuity_resolved_plan", StringComparison.Ordinal))
            {
                result.Errors.Add(
                    "artifact_type must be ai_revit_action_plan, normalized_room_shell_plan, or continuity_resolved_plan.");
            }
            if (!plan.NeedsUserConfirmation)
            {
                result.Errors.Add("needs_user_confirmation must be true.");
            }

            var claimedSourceIds = new HashSet<string>(StringComparer.Ordinal);
            var actionIds = new HashSet<string>(StringComparer.Ordinal);
            var hostKeys = new HashSet<string>(StringComparer.Ordinal);
            List<AiRevitAction> actions = plan.IsContinuityResolvedPlan
                ? plan.CanonicalActions
                : plan.Actions;
            foreach (AiRevitAction action in actions)
            {
                if (string.IsNullOrWhiteSpace(action.ActionId) ||
                    !actionIds.Add(action.ActionId))
                {
                    result.Errors.Add("Every action_id must be non-blank and unique.");
                }
                ValidateAction(
                    action,
                    plan,
                    claimedSourceIds,
                    hostKeys,
                    result);
            }
            if (plan.IsNormalizedRoomShell)
            {
                ValidateNormalizedEnvelope(plan, result);
                ValidateCoordinateStatus(plan.CoordinateStatus, result);
                ValidateConsolidations(plan, actionIds, result);
            }
            if (plan.IsContinuityResolvedPlan)
            {
                ValidateContinuityEnvelope(plan, actionIds, result);
                ValidateCoordinateStatus(plan.CoordinateStatus, result);
            }
            return result;
        }

        private static void ValidateAction(
            AiRevitAction action,
            AiRevitActionPlan plan,
            HashSet<string> claimedSourceIds,
            HashSet<string> hostKeys,
            ActionPlanValidationResult result)
        {
            string prefix = string.IsNullOrWhiteSpace(action.ActionId)
                ? "Action"
                : action.ActionId;
            if (!AllowedActions.Contains(action.Action))
            {
                result.Errors.Add($"{prefix}: unsupported action '{action.Action}'.");
                return;
            }
            if (action.SourceIds.Count == 0 || action.SourceIds.Any(string.IsNullOrWhiteSpace))
            {
                result.Errors.Add($"{prefix}: source_ids are required.");
            }
            var actionSourceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string sourceId in action.SourceIds)
            {
                if (!actionSourceIds.Add(sourceId))
                {
                    result.Errors.Add($"{prefix}: duplicate source ID '{sourceId}'.");
                    continue;
                }
                if (!plan.IsNormalizedRoomShell &&
                    !plan.IsContinuityResolvedPlan &&
                    !claimedSourceIds.Add(sourceId))
                {
                    result.Errors.Add($"{prefix}: duplicate source ID '{sourceId}'.");
                }
            }

            if (action.Action == "merge_wall_fragments")
            {
                result.Warnings.Add($"{prefix}: merge is warning-only in v1.");
                return;
            }
            if (plan.IsNormalizedRoomShell || plan.IsContinuityResolvedPlan)
            {
                ValidateApproval(action, prefix, result);
                if (action.Action == "create_wall_opening")
                {
                    ValidateOpening(action, prefix, result);
                    return;
                }
                if (action.Action == "place_hosted_family")
                {
                    ValidateHostedFamily(action, prefix, result);
                    return;
                }
                if (action.Action == "create_wall")
                {
                    string? hostKey = action.Parameters.HostKey;
                    if (string.IsNullOrWhiteSpace(hostKey) || !hostKeys.Add(hostKey!))
                    {
                        result.Errors.Add($"{prefix}: shell wall host_key must be unique.");
                    }
                }
                if (action.Action == "create_column" ||
                    action.Action == "create_beam")
                {
                    ValidateStructuralAction(action, prefix, result);
                    return;
                }
            }
            if (!action.Action.StartsWith("create_", StringComparison.Ordinal))
            {
                return;
            }

            AiRevitParameters parameters = action.Parameters;
            if (string.IsNullOrWhiteSpace(parameters.Revit.Level) ||
                string.IsNullOrWhiteSpace(parameters.Revit.TargetType))
            {
                result.Errors.Add($"{prefix}: Revit level and target type are required.");
            }
            if (string.IsNullOrWhiteSpace(parameters.Geometry.Kind))
            {
                result.Errors.Add($"{prefix}: geometry_for_revit is required.");
            }
            if (string.IsNullOrWhiteSpace(parameters.Projection.Mode))
            {
                result.Errors.Add($"{prefix}: projection mode is required.");
            }
            string ruleStatus = parameters.RuleStatus ?? string.Empty;
            if (!plan.IsNormalizedRoomShell &&
                !plan.IsContinuityResolvedPlan &&
                ruleStatus.IndexOf("strong_", StringComparison.OrdinalIgnoreCase) != 0)
            {
                result.Errors.Add($"{prefix}: only strong candidates may be created.");
            }
            if (parameters.Inference.HasInferredGeometry &&
                !parameters.Inference.InferredGeometryAllowed)
            {
                result.Errors.Add($"{prefix}: inferred geometry is disabled.");
            }

            CoordinateStatus coordinates =
                parameters.CoordinateStatus.Source == null
                    ? plan.CoordinateStatus
                    : parameters.CoordinateStatus;
            if (coordinates.Source == "project_transform_pending" &&
                !coordinates.AllowLocalPlacementForDemo)
            {
                result.Errors.Add($"{prefix}: local placement is forbidden.");
            }

            ValidateGeometry(action, prefix, result);
        }

        private static void ValidateGeometry(
            AiRevitAction action,
            string prefix,
            ActionPlanValidationResult result)
        {
            RevitGeometry geometry = action.Parameters.Geometry;
            if (action.Action == "create_wall")
            {
                if (action.Parameters.Projection.Mode !=
                    "project_centerline_to_wall_base_plane" &&
                    action.Parameters.Projection.Mode !=
                    "use_normalized_wall_centerline")
                {
                    result.Errors.Add($"{prefix}: invalid wall projection mode.");
                }
                if (geometry.Centerline.Count != 2 ||
                    geometry.Centerline.Any(point => point.Count != 3) ||
                    geometry.Centerline.SelectMany(point => point).Any(value => !IsFinite(value)) ||
                    !geometry.HeightM.HasValue ||
                    geometry.HeightM <= 0 ||
                    !geometry.ThicknessM.HasValue ||
                    geometry.ThicknessM <= 0)
                {
                    result.Errors.Add($"{prefix}: invalid wall geometry.");
                }
                return;
            }

            if (action.Action == "create_column")
            {
                if (action.Parameters.Projection.Mode != "project_column_to_level" ||
                    geometry.Center.Count != 3 ||
                    geometry.Center.Any(value => !IsFinite(value)) ||
                    !geometry.BaseElevationM.HasValue ||
                    !geometry.TopElevationM.HasValue ||
                    geometry.TopElevationM <= geometry.BaseElevationM ||
                    geometry.RoundedSectionM.Count != 2 ||
                    geometry.RoundedSectionM.Any(value => !IsFinite(value) || value <= 0))
                {
                    result.Errors.Add($"{prefix}: invalid column geometry.");
                }
                return;
            }

            if (action.Action == "create_beam")
            {
                if (action.Parameters.Projection.Mode != "project_beam_centerline" ||
                    geometry.Centerline.Count != 2 ||
                    geometry.Centerline.Any(point => point.Count != 3) ||
                    geometry.Centerline.SelectMany(point => point)
                        .Any(value => !IsFinite(value)) ||
                    geometry.RoundedSectionM.Count != 2 ||
                    geometry.RoundedSectionM.Any(value => !IsFinite(value) || value <= 0))
                {
                    result.Errors.Add($"{prefix}: invalid beam geometry.");
                }
                return;
            }

            if (action.Parameters.Projection.Mode != "project_profile_to_horizontal_plane")
            {
                result.Errors.Add($"{prefix}: invalid horizontal projection mode.");
            }
            ProfileBounds? bounds = geometry.ProfileBounds;
            if (bounds == null ||
                bounds.Min.Count != 3 ||
                bounds.Max.Count != 3 ||
                bounds.Min.Concat(bounds.Max).Any(value => !IsFinite(value)) ||
                !geometry.ElevationM.HasValue ||
                !IsFinite(geometry.ElevationM.Value) ||
                bounds.Max[0] <= bounds.Min[0] ||
                bounds.Max[1] <= bounds.Min[1])
            {
                result.Errors.Add($"{prefix}: invalid horizontal profile geometry.");
            }
        }

        private static bool IsFinite(double value) =>
            !double.IsNaN(value) && !double.IsInfinity(value);

        private static void ValidateNormalizedEnvelope(
            AiRevitActionPlan plan,
            ActionPlanValidationResult result)
        {
            if (string.IsNullOrWhiteSpace(plan.SourceActionPlan) ||
                string.IsNullOrWhiteSpace(plan.SourceActionPlanIdentity) ||
                string.IsNullOrWhiteSpace(plan.SourceReviewHandoff) ||
                string.IsNullOrWhiteSpace(plan.SourceReviewHandoffIdentity))
            {
                result.Errors.Add("Normalized plan source paths and identities are required.");
            }
            if (string.IsNullOrWhiteSpace(plan.RoomId))
            {
                result.Errors.Add("Normalized plan room_id is required.");
            }
            if (!string.Equals(
                plan.Footprint.Kind,
                "orthogonal_four_sided",
                StringComparison.Ordinal) ||
                plan.Footprint.Corners.Count != 4 ||
                plan.Footprint.ClosureGapM > plan.EffectiveTolerances.ClosureM)
            {
                result.Errors.Add("Normalized plan must contain a valid closed four-side footprint.");
            }
            if (plan.DominantSurfaces.HeightM <= 0)
            {
                result.Errors.Add("Normalized dominant surface height must be positive.");
            }
            if (plan.Actions.Count(item => item.Action == "create_wall") < 4)
            {
                result.Errors.Add("Normalized room shell must contain at least four walls.");
            }
        }

        private static void ValidateCoordinateStatus(
            CoordinateStatus coordinates,
            ActionPlanValidationResult result)
        {
            if (coordinates.LocalToProject.Count == 0)
            {
                if (coordinates.Source == "project_transform_pending" &&
                    !coordinates.AllowLocalPlacementForDemo)
                {
                    result.Errors.Add(
                        "Normalized plan requires a configured local_to_project transform.");
                }
                return;
            }
            try
            {
                RevitProjectionService.EffectiveMatrix(coordinates);
            }
            catch (Exception ex)
            {
                result.Errors.Add($"Invalid local_to_project transform: {ex.Message}");
            }
            if (string.Equals(
                    coordinates.Status,
                    "missing",
                    StringComparison.OrdinalIgnoreCase) &&
                !coordinates.AllowLocalPlacementForDemo)
            {
                result.Errors.Add(
                    "Missing local_to_project transform blocks non-demo execution.");
            }
        }

        private static void ValidateConsolidations(
            AiRevitActionPlan plan,
            HashSet<string> actionIds,
            ActionPlanValidationResult result)
        {
            var superseded = new HashSet<string>(StringComparer.Ordinal);
            foreach (ConsolidationRecord record in plan.Consolidations)
            {
                if (string.IsNullOrWhiteSpace(record.CanonicalActionId) ||
                    !actionIds.Contains(record.CanonicalActionId))
                {
                    result.Errors.Add(
                        "Consolidation canonical_action_id must identify an emitted action.");
                }
                if (record.SourceActionIds.Count < 2 ||
                    record.MergedSourceIds.Count == 0 ||
                    string.IsNullOrWhiteSpace(record.Rule) ||
                    record.EffectiveOverlapToleranceM <= 0)
                {
                    result.Errors.Add(
                        $"{record.CanonicalActionId}: invalid consolidation provenance.");
                }
                foreach (string actionId in record.SupersededActionIds)
                {
                    if (string.IsNullOrWhiteSpace(actionId) ||
                        !superseded.Add(actionId))
                    {
                        result.Errors.Add(
                            "Superseded action IDs must be non-blank and unique.");
                    }
                }
            }
        }

        private static void ValidateContinuityEnvelope(
            AiRevitActionPlan plan,
            HashSet<string> actionIds,
            ActionPlanValidationResult result)
        {
            if (plan.CanonicalActions.Count == 0 &&
                plan.SupersededActions.Count > 0)
            {
                result.Errors.Add(
                    "Continuity plan cannot supersede actions without canonical actions.");
            }

            var superseded = new HashSet<string>(StringComparer.Ordinal);
            foreach (SupersededActionRecord record in plan.SupersededActions)
            {
                if (string.IsNullOrWhiteSpace(record.SupersededActionId) ||
                    !superseded.Add(record.SupersededActionId))
                {
                    result.Errors.Add(
                        "Superseded action IDs must be non-blank and unique.");
                }
                if (string.IsNullOrWhiteSpace(record.CanonicalActionId) ||
                    !actionIds.Contains(record.CanonicalActionId))
                {
                    result.Errors.Add(
                        "Superseded action canonical_action_id must identify a canonical action.");
                }
            }

            foreach (ContinuityGroupRecord group in plan.ContinuityGroups)
            {
                if (string.IsNullOrWhiteSpace(group.GroupId) ||
                    string.IsNullOrWhiteSpace(group.Category) ||
                    group.MemberCandidateIds.Count == 0 ||
                    string.IsNullOrWhiteSpace(group.MergeStatus))
                {
                    result.Errors.Add("Continuity groups require id, category, members, and status.");
                }
            }

            foreach (HostedDependencyRemap remap in plan.HostedDependencyRemaps)
            {
                if (string.Equals(remap.Status, "remapped", StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrWhiteSpace(remap.DependentActionId) ||
                     string.IsNullOrWhiteSpace(remap.CanonicalHostActionId)))
                {
                    result.Errors.Add(
                        "Remapped hosted dependencies require dependent and canonical host action IDs.");
                }
            }
        }

        private static void ValidateStructuralAction(
            AiRevitAction action,
            string prefix,
            ActionPlanValidationResult result)
        {
            if (string.IsNullOrWhiteSpace(action.Parameters.Revit.Level) ||
                string.IsNullOrWhiteSpace(action.Parameters.Revit.TargetType))
            {
                result.Errors.Add(
                    $"{prefix}: structural Revit level and target type are required.");
            }
            FamilyMatchDecision match = action.Parameters.FamilyMatch;
            if (match.RoundedTargetDimensionsM.Count != 2 ||
                match.RoundedTargetDimensionsM.Any(
                    value => !IsFinite(value) || value <= 0) ||
                string.IsNullOrWhiteSpace(match.GeneratedTypeName))
            {
                result.Errors.Add(
                    $"{prefix}: structural family realization target is invalid.");
            }
            ValidateGeometry(action, prefix, result);
        }

        private static void ValidateApproval(
            AiRevitAction action,
            string prefix,
            ActionPlanValidationResult result)
        {
            InferenceApproval approval = action.Parameters.Approval;
            if (!approval.Required)
            {
                return;
            }
            if (!string.Equals(approval.State, "pending", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(approval.State, "approved", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(approval.State, "rejected", StringComparison.OrdinalIgnoreCase))
            {
                result.Errors.Add($"{prefix}: approval state is invalid.");
            }
        }

        private static void ValidateOpening(
            AiRevitAction action,
            string prefix,
            ActionPlanValidationResult result)
        {
            if (string.IsNullOrWhiteSpace(action.Parameters.HostKey))
            {
                result.Errors.Add($"{prefix}: opening host_key is required.");
            }
            OpeningGeometry opening = action.Parameters.Opening;
            if (opening.CornerPoints.Count != 2 ||
                opening.CornerPoints.Any(point => point.Count != 3) ||
                opening.CornerPoints.SelectMany(point => point).Any(value => !IsFinite(value)) ||
                !opening.WidthM.HasValue || opening.WidthM <= 0 ||
                !opening.HeightM.HasValue || opening.HeightM <= 0)
            {
                result.Errors.Add($"{prefix}: invalid rectangular opening geometry.");
                return;
            }
            bool isDoor = string.Equals(
                opening.Kind,
                "door",
                StringComparison.OrdinalIgnoreCase);
            double minimumWidth = isDoor ? 0.60 : 0.35;
            double minimumHeight = isDoor ? 1.80 : 0.35;
            if (opening.WidthM.Value < minimumWidth ||
                opening.HeightM.Value < minimumHeight)
            {
                result.Errors.Add(
                    $"{prefix}: {opening.Kind} dimensions are below sanity thresholds.");
            }
            if (isDoor && (opening.BaseOrSillM ?? 0.0) > 0.20)
            {
                result.Errors.Add(
                    $"{prefix}: door base must remain close to floor level.");
            }
            if (action.Parameters.Fallback.RawOpeningApproved &&
                !action.Parameters.Fallback.AllowRawOpening)
            {
                result.Errors.Add(
                    $"{prefix}: raw opening approval requires fallback to be enabled.");
            }
        }

        private static void ValidateHostedFamily(
            AiRevitAction action,
            string prefix,
            ActionPlanValidationResult result)
        {
            if (string.IsNullOrWhiteSpace(action.Parameters.OpeningActionId) ||
                string.IsNullOrWhiteSpace(action.Parameters.HostKey) ||
                string.IsNullOrWhiteSpace(action.Parameters.FamilyCategory))
            {
                result.Errors.Add(
                    $"{prefix}: hosted family requires opening_action_id, host_key, and family_category.");
            }
            FamilyMatchDecision match = action.Parameters.FamilyMatch;
            if (match.MaximumAllowedHeightM.HasValue)
            {
                double maximum = match.MaximumAllowedHeightM.Value;
                if (!IsFinite(maximum) || maximum <= 0)
                {
                    result.Errors.Add(
                        $"{prefix}: maximum_allowed_height_m must be finite and positive.");
                }
                else if (match.RoundedTargetDimensionsM.Count >= 2 &&
                    match.RoundedTargetDimensionsM[1] > maximum + 1e-9)
                {
                    result.Errors.Add(
                        $"{prefix}: hosted family target exceeds maximum_allowed_height_m.");
                }
            }
            if (match.HeadClearanceM.HasValue &&
                (!IsFinite(match.HeadClearanceM.Value) ||
                 match.HeadClearanceM.Value <= 0))
            {
                result.Errors.Add(
                    $"{prefix}: head_clearance_m must be finite and positive.");
            }
        }
    }
}

