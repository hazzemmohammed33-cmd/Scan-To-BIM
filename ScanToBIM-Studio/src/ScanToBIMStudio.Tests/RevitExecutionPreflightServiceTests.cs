using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitExecutionPreflightServiceTests
    {
        [Fact]
        public void ValidateAvailableReferences_AllowsGenericTypeFallback()
        {
            var plan = new AiRevitActionPlan
            {
                Actions = new List<AiRevitAction>
                {
                    CreateAction("wall_1", "create_wall", "Missing Level", "Missing Wall"),
                    CreateAction("floor_1", "create_floor", "Level 1", "Missing Floor")
                }
            };

            IReadOnlyList<string> errors =
                RevitExecutionReferenceValidator.Validate(
                    plan,
                    new[] { "Level 1" },
                    new[] { "Basic Wall" },
                    new[] { "Generic Floor" },
                    new[] { "Generic Ceiling" });

            Assert.Single(errors);
            Assert.Contains(errors, item => item.Contains("Missing Level"));
        }

        [Fact]
        public void ValidateAvailableReferences_RejectsMissingTypeWhenCategoryHasNoTypes()
        {
            var plan = new AiRevitActionPlan
            {
                Actions = new List<AiRevitAction>
                {
                    CreateAction("floor_1", "create_floor", "Level 1", "Finish Floor 100mm")
                }
            };

            IReadOnlyList<string> errors =
                RevitExecutionReferenceValidator.Validate(
                    plan,
                    new[] { "Level 1" },
                    new[] { "Basic Wall" },
                    System.Array.Empty<string>(),
                    new[] { "Generic Ceiling" });

            Assert.Single(errors);
            Assert.Contains("Finish Floor 100mm", errors[0]);
        }

        [Theory]
        [InlineData("create_wall", "Basic Wall")]
        [InlineData("create_floor", "Generic Floor")]
        [InlineData("create_ceiling", "Generic Ceiling")]
        public void IsDefaultAlias_AcceptsDocumentedDemoAliases(
            string action,
            string type)
        {
            Assert.True(
                RevitTypeAliasPolicy.IsDefaultAlias(action, type));
        }

        [Fact]
        public void ValidateTopology_AcceptsDependentOpeningAndFamily()
        {
            IReadOnlyList<string> errors =
                RevitTopologyReferenceValidator.Validate(
                    RoomShellPlanFixture.CreatePlan());

            Assert.Empty(errors);
        }

        [Fact]
        public void ValidateTopology_RejectsMissingOpeningHost()
        {
            AiRevitActionPlan plan = RoomShellPlanFixture.CreatePlan();
            plan.Actions.Find(item => item.Action == "create_wall_opening")!
                .Parameters.HostKey = "wall:missing";

            IReadOnlyList<string> errors =
                RevitTopologyReferenceValidator.Validate(plan);

            Assert.Contains(errors, item => item.Contains("was not found"));
        }

        [Theory]
        [InlineData("create_column")]
        [InlineData("create_beam")]
        public void ValidateAvailableReferences_RejectsMissingStructuralLevel(
            string action)
        {
            var plan = new AiRevitActionPlan
            {
                Actions = new List<AiRevitAction>
                {
                    CreateAction(
                        "structural_1",
                        action,
                        "Missing Level",
                        "Generated Type")
                }
            };

            IReadOnlyList<string> errors =
                RevitExecutionReferenceValidator.Validate(
                    plan,
                    new[] { "Level 1" },
                    new[] { "Basic Wall" },
                    new[] { "Generic Floor" },
                    new[] { "Generic Ceiling" });

            Assert.Single(errors);
            Assert.Contains("Missing Level", errors[0]);
        }

        private static AiRevitAction CreateAction(
            string id,
            string action,
            string level,
            string type)
        {
            return new AiRevitAction
            {
                ActionId = id,
                Action = action,
                Parameters = new AiRevitParameters
                {
                    Revit = new RevitTarget
                    {
                        Level = level,
                        TargetType = type
                    }
                }
            };
        }
    }
}

