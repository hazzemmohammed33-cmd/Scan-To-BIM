using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitActionPlanValidatorTests
    {
        [Fact]
        public void Validate_AcceptsNormalizedRoomShellFixture()
        {
            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(
                    RoomShellPlanFixture.CreatePlan());

            Assert.True(result.IsValid, string.Join("\n", result.Errors));
        }

        [Fact]
        public void Validate_AcceptsSegmentedNormalizedRoomShell()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            AiRevitAction segment = CloneAction(
                plan.Actions.First(item => item.Action == "create_wall"));
            segment.ActionId = "wall_south_02";
            segment.Parameters.HostKey = "wall:south:02";

            plan.Actions.Insert(2, segment);

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.True(result.IsValid, string.Join("\n", result.Errors));
        }

        [Fact]
        public void Validate_RejectsInvalidOpeningHostAndGeometry()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            AiRevitAction opening = plan.Actions.Single(
                item => item.Action == "create_wall_opening");
            opening.Parameters.HostKey = string.Empty;
            opening.Parameters.Opening.CornerPoints.Clear();

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.Contains(result.Errors, item => item.Contains("host_key"));
            Assert.Contains(
                result.Errors,
                item => item.Contains("opening geometry"));
        }

        [Fact]
        public void Validate_PreservesLegacyDuplicateSourceProtection()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.ArtifactType = "ai_revit_action_plan";
            plan.Actions[1].SourceIds = plan.Actions[0].SourceIds.ToList();

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.Contains(
                result.Errors,
                item => item.Contains("duplicate source ID"));
        }

        [Fact]
        public void Validate_AllowsContinuityResolvedActionsToShareSourceProvenance()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.ArtifactType = "continuity_resolved_plan";
            plan.CanonicalActions = plan.Actions
                .Where(item => item.Action == "create_wall")
                .Take(2)
                .Select(CloneAction)
                .ToList();
            plan.CanonicalActions[0].SourceIds =
                new List<string> { "segment_000001", "segment_000008" };
            plan.CanonicalActions[1].SourceIds =
                new List<string> { "segment_000001", "segment_000008" };

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.True(result.IsValid, string.Join("\n", result.Errors));
        }

        [Fact]
        public void Validate_RejectsDuplicateSourceWithinOneContinuityAction()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.ArtifactType = "continuity_resolved_plan";
            plan.CanonicalActions = plan.Actions
                .Where(item => item.Action == "create_wall")
                .Take(1)
                .Select(CloneAction)
                .ToList();
            plan.CanonicalActions[0].SourceIds =
                new List<string> { "segment_000001", "segment_000001" };

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.Contains(
                result.Errors,
                item => item.Contains("duplicate source ID"));
        }

        [Fact]
        public void Validate_RejectsUndersizedDoorAndUnenabledFallbackApproval()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            AiRevitAction opening = plan.Actions.Single(
                item => item.Action == "create_wall_opening");
            opening.Parameters.Opening.WidthM = 0.30;
            opening.Parameters.Opening.HeightM = 1.20;
            opening.Parameters.Fallback.RawOpeningApproved = true;

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.Contains(
                result.Errors,
                item => item.Contains("sanity thresholds"));
            Assert.Contains(
                result.Errors,
                item => item.Contains("fallback to be enabled"));
        }

        [Fact]
        public void Validate_RejectsDoorFamilyAboveStructuralHeightLimit()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            AiRevitAction family = plan.Actions.Single(
                item => item.Action == "place_hosted_family");
            family.Parameters.FamilyMatch.RoundedTargetDimensionsM =
                new List<double> { 0.8, 2.134 };
            family.Parameters.FamilyMatch.MaximumAllowedHeightM = 2.105;
            family.Parameters.FamilyMatch.HeadClearanceM = 0.015;

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.Contains(
                result.Errors,
                item => item.Contains("exceeds maximum_allowed_height_m"));
        }

        [Fact]
        public void Validate_AcceptsStructuralActionsAndRejectsMalformedTransform()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Actions.Add(RoomShellPlanFixture.Column());
            plan.Actions.Add(RoomShellPlanFixture.Beam());

            ActionPlanValidationResult valid =
                new RevitActionPlanValidator().Validate(plan);
            Assert.True(valid.IsValid, string.Join("\n", valid.Errors));

            plan.CoordinateStatus.LocalToProject =
                Enumerable.Repeat(0.0, 16).ToList();
            ActionPlanValidationResult invalid =
                new RevitActionPlanValidator().Validate(plan);
            Assert.Contains(
                invalid.Errors,
                item => item.Contains("local_to_project"));
        }

        [Fact]
        public void Validate_RejectsInvalidConsolidationProvenance()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Consolidations.Add(
                new ConsolidationRecord
                {
                    CanonicalActionId = "missing",
                    Rule = "column_overlap",
                    EffectiveOverlapToleranceM = 0.02,
                    SourceActionIds = new List<string> { "a", "b" },
                    MergedSourceIds = new List<string> { "segment_a" }
                });

            ActionPlanValidationResult result =
                new RevitActionPlanValidator().Validate(plan);

            Assert.Contains(
                result.Errors,
                item => item.Contains("canonical_action_id"));
        }

        private static AiRevitAction CloneAction(AiRevitAction action)
        {
            var options = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };
            string json = System.Text.Json.JsonSerializer.Serialize(
                action,
                options);
            return System.Text.Json.JsonSerializer.Deserialize<AiRevitAction>(
                json,
                options)!;
        }
    }
}
