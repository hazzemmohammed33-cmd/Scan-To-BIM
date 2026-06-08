using ScanToBIMStudio.ScanToBim;
using System;
using System.Collections.Generic;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitOpeningGeometryTests
    {
        [Fact]
        public void ValidateCornerPoints_AcceptsFiniteDistinctCorners()
        {
            RevitOpeningCreationService.ValidateCornerPoints(
                new List<List<double>>
                {
                    new List<double> { 5, 1, 0 },
                    new List<double> { 5, 2, 2.1 }
                });
        }

        [Fact]
        public void ValidateCornerPoints_RejectsDegenerateCorners()
        {
            Assert.Throws<InvalidOperationException>(
                () => RevitOpeningCreationService.ValidateCornerPoints(
                    new List<List<double>>
                    {
                        new List<double> { 1, 1, 1 },
                        new List<double> { 1, 1, 1 }
                    }));
        }
    }
}
