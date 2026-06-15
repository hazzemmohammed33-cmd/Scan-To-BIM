using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;
using System.Reflection;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitHostedFamilyServiceTests
    {
        [Fact]
        public void PrepareDecision_PreservesExplicitDoorFamilyTarget()
        {
            AiRevitAction family = FamilyAction(0.975, 2.1);
            AiRevitAction opening = OpeningAction(0.9, 2.1);

            PrepareDecision(family, opening);

            Assert.Equal(
                new[] { 0.975, 2.1 },
                family.Parameters.FamilyMatch.RoundedTargetDimensionsM);
            Assert.Equal(
                "ScanToBIM_Door_975x2100mm",
                family.Parameters.FamilyMatch.GeneratedTypeName);
        }

        [Fact]
        public void PrepareDecision_DerivesTargetForLegacyPlan()
        {
            AiRevitAction family = FamilyAction();
            AiRevitAction opening = OpeningAction(0.9, 2.1);

            PrepareDecision(family, opening);

            Assert.Equal(
                new[] { 0.9, 2.1 },
                family.Parameters.FamilyMatch.RoundedTargetDimensionsM);
            Assert.Equal(
                "ScanToBIM_Door_900x2100mm",
                family.Parameters.FamilyMatch.GeneratedTypeName);
        }

        private static AiRevitAction FamilyAction(
            double? width = null,
            double? height = null)
        {
            var decision = new FamilyMatchDecision();
            if (width.HasValue && height.HasValue)
            {
                decision.RoundedTargetDimensionsM = new List<double>
                {
                    width.Value,
                    height.Value
                };
                decision.GeneratedTypeName =
                    RevitFamilyTypeRealizationService.GeneratedTypeName(
                        "Door",
                        width.Value,
                        height.Value);
            }
            return new AiRevitAction
            {
                Parameters = new AiRevitParameters
                {
                    FamilyMatch = decision
                }
            };
        }

        private static AiRevitAction OpeningAction(double width, double height) =>
            new AiRevitAction
            {
                Parameters = new AiRevitParameters
                {
                    Opening = new OpeningGeometry
                    {
                        Kind = "door",
                        WidthM = width,
                        HeightM = height,
                        RoundedWidthM = width,
                        RoundedHeightM = height
                    }
                }
            };

        private static void PrepareDecision(
            AiRevitAction family,
            AiRevitAction opening)
        {
            MethodInfo method = typeof(RevitHostedFamilyService).GetMethod(
                "PrepareDecision",
                BindingFlags.NonPublic | BindingFlags.Static)!;
            method.Invoke(null, new object[] { family, opening });
        }
    }
}
