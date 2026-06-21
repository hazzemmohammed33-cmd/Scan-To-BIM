using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitFamilyTypeRealizationServiceTests
    {
        [Fact]
        public void SelectNearest_UsesDimensionsThenStableNames()
        {
            var candidates = new[]
            {
                Candidate("B", "Type B", 1.2, 1.5),
                Candidate("A", "Type A", 1.2, 1.5),
                Candidate("C", "Type C", 0.8, 1.0)
            };

            FamilyTypeCandidate? selected =
                RevitFamilyTypeRealizationService.SelectNearest(
                    candidates,
                    1.15,
                    1.45);

            Assert.NotNull(selected);
            Assert.Equal("A", selected!.FamilyName);
        }

        [Theory]
        [InlineData("Window", 2.05, 1.70, "ScanToBIM_Window_2050x1700mm")]
        [InlineData("Door", 0.80, 2.10, "ScanToBIM_Door_800x2100mm")]
        public void GeneratedTypeName_IsDeterministic(
            string category,
            double first,
            double second,
            string expected)
        {
            Assert.Equal(
                expected,
                RevitFamilyTypeRealizationService.GeneratedTypeName(
                    category,
                    first,
                    second));
        }

        [Fact]
        public void PreferFamily_UsesArchitecturalRectangularColumnWhenAvailable()
        {
            var candidates = new[]
            {
                Candidate("UC-Universal Columns-Column", "UC 203", 0.2, 0.2),
                Candidate("M_Rectangular Column", "475 x 610mm", 0.475, 0.610)
            };

            List<FamilyTypeCandidate> preferred =
                RevitFamilyTypeRealizationService.PreferFamily(
                    candidates,
                    "M_Rectangular Column");

            Assert.Single(preferred);
            Assert.Equal("M_Rectangular Column", preferred[0].FamilyName);
        }

        [Fact]
        public void SelectNearestWithinMaximumHeight_RejectsCloserOversizedDoor()
        {
            var candidates = new[]
            {
                Candidate("M_Single-Flush", "0762 x 2134mm", 0.762, 2.134),
                Candidate("Safe Door", "0800 x 2000mm", 0.800, 2.000)
            };

            FamilyTypeCandidate? selected =
                RevitFamilyTypeRealizationService
                    .SelectNearestWithinMaximumHeight(
                        candidates,
                        0.775,
                        2.100,
                        2.105);

            Assert.NotNull(selected);
            Assert.Equal("0800 x 2000mm", selected!.TypeName);
            Assert.False(
                RevitFamilyTypeRealizationService.WithinMaximumHeight(
                    2.134,
                    2.105));
        }

        private static FamilyTypeCandidate Candidate(
            string family,
            string type,
            double first,
            double second)
        {
            return new FamilyTypeCandidate
            {
                FamilyName = family,
                TypeName = type,
                FirstDimensionM = first,
                SecondDimensionM = second
            };
        }
    }
}
