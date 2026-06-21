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

        [Fact]
        public void PrepareDecision_ClampsDoorTargetToStructuralHeightLimit()
        {
            AiRevitAction family = FamilyAction(0.775, 2.134);
            family.Parameters.FamilyMatch.MaximumAllowedHeightM = 2.105;
            AiRevitAction opening = OpeningAction(0.7, 2.09);

            PrepareDecision(family, opening);

            Assert.Equal(
                new[] { 0.775, 2.105 },
                family.Parameters.FamilyMatch.RoundedTargetDimensionsM);
            Assert.Equal(
                "ScanToBIM_Door_775x2105mm",
                family.Parameters.FamilyMatch.GeneratedTypeName);
        }

        [Fact]
        public void PrepareDecision_ClampsWindowTargetToArchitecturalHeightLimit()
        {
            AiRevitAction family = FamilyAction(2.05, 1.85, "Window");
            family.Parameters.FamilyMatch.MaximumAllowedHeightM = 1.60;
            AiRevitAction opening = OpeningAction(2.05, 1.60, "window");

            PrepareDecision(family, opening);

            Assert.Equal(
                new[] { 2.05, 1.60 },
                family.Parameters.FamilyMatch.RoundedTargetDimensionsM);
            Assert.Equal(
                "ScanToBIM_Window_2050x1600mm",
                family.Parameters.FamilyMatch.GeneratedTypeName);
        }

        private static AiRevitAction FamilyAction(
            double? width = null,
            double? height = null,
            string category = "Door")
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
                        category,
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

        private static AiRevitAction OpeningAction(
            double width,
            double height,
            string kind = "door") =>
            new AiRevitAction
            {
                Parameters = new AiRevitParameters
                {
                    Opening = new OpeningGeometry
                    {
                        Kind = kind,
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
