using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitExecutionPreflightServiceTests
    {
        [Fact]
        public void ValidateAvailableReferences_AggregatesAllMissingLevelsAndTypes()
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

            Assert.Equal(3, errors.Count);
            Assert.Contains(errors, item => item.Contains("Missing Level"));
            Assert.Contains(errors, item => item.Contains("Missing Wall"));
            Assert.Contains(errors, item => item.Contains("Missing Floor"));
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

