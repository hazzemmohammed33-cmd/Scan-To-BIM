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
            if (!string.Equals(plan.ArtifactType, "ai_revit_action_plan", StringComparison.Ordinal))
            {
                result.Errors.Add("artifact_type must be ai_revit_action_plan.");
            }
            if (!plan.NeedsUserConfirmation)
            {
                result.Errors.Add("needs_user_confirmation must be true.");
            }

            var claimedSourceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (AiRevitAction action in plan.Actions)
            {
                ValidateAction(action, plan.CoordinateStatus, claimedSourceIds, result);
            }
            return result;
        }

        private static void ValidateAction(
            AiRevitAction action,
            CoordinateStatus planCoordinates,
            HashSet<string> claimedSourceIds,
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
            foreach (string sourceId in action.SourceIds)
            {
                if (!claimedSourceIds.Add(sourceId))
                {
                    result.Errors.Add($"{prefix}: duplicate source ID '{sourceId}'.");
                }
            }

            if (action.Action == "merge_wall_fragments")
            {
                result.Warnings.Add($"{prefix}: merge is warning-only in v1.");
                return;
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
            if (ruleStatus.IndexOf("strong_", StringComparison.OrdinalIgnoreCase) != 0)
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
                    ? planCoordinates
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
                    "project_centerline_to_wall_base_plane")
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
    }
}

