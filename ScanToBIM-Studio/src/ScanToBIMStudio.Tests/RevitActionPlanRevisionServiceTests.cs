using ScanToBIMStudio.ScanToBim;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class RevitActionPlanRevisionServiceTests
    {
        [Fact]
        public void Revise_PreservesActionAndSourceIdentity()
        {
            AiRevitActionPlan original = CreatePlan();
            var service = new RevitActionPlanRevisionService();

            AiRevitActionPlan revised = service.Revise(
                original,
                new[]
                {
                    new ActionRevision
                    {
                        ActionId = "action_0001",
                        Level = "Level 2",
                        TargetType = "Interior Partition",
                        WallThicknessM = 0.15
                    }
                });

            Assert.Equal("action_0001", revised.Actions[0].ActionId);
            Assert.Equal(new[] { "segment_000001" }, revised.Actions[0].SourceIds);
            Assert.Equal("revit_segment_000001", revised.Actions[0].Parameters.CandidateId);
            Assert.Equal("Level 2", revised.Actions[0].Parameters.Revit.Level);
            Assert.Equal(0.15, revised.Actions[0].Parameters.Geometry.ThicknessM);
            Assert.Equal("Level 1", original.Actions[0].Parameters.Revit.Level);
        }

        [Fact]
        public void SaveRevised_PersistsOnlyValidatedCorrections()
        {
            string path = Path.Combine(
                Path.GetTempPath(),
                "revised-ai-plan-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var service = new RevitActionPlanRevisionService();
                service.SaveRevised(
                    CreatePlan(),
                    new[]
                    {
                        new ActionRevision
                        {
                            ActionId = "action_0001",
                            Action = "review"
                        }
                    },
                    path);

                AiRevitActionPlan saved = AiRevitActionPlan.Load(path);
                Assert.Equal("review", saved.Actions[0].Action);
                Assert.Empty(saved.Actions[0].Parameters.Geometry.Centerline);
                Assert.Equal(new[] { "segment_000001" }, saved.Actions[0].SourceIds);
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        [Fact]
        public void Revise_RejectsUnsupportedOrUnsavedTransientChanges()
        {
            AiRevitActionPlan original = CreatePlan();
            var service = new RevitActionPlanRevisionService();

            Assert.Throws<InvalidOperationException>(
                () => service.Revise(
                    original,
                    new[]
                    {
                        new ActionRevision
                        {
                            ActionId = "action_0001",
                            Action = "create_floor"
                        }
                    }));
            Assert.Equal("create_wall", original.Actions[0].Action);
            Assert.Equal("Level 1", original.Actions[0].Parameters.Revit.Level);
        }

        private static AiRevitActionPlan CreatePlan()
        {
            return new AiRevitActionPlan
            {
                SchemaVersion = "1.0",
                ArtifactType = "ai_revit_action_plan",
                MessageToUser = "Confirm.",
                NeedsUserConfirmation = true,
                CoordinateStatus = new CoordinateStatus
                {
                    Source = "project_transform_pending",
                    AllowLocalPlacementForDemo = true
                },
                Actions = new List<AiRevitAction>
                {
                    new AiRevitAction
                    {
                        ActionId = "action_0001",
                        Action = "create_wall",
                        SourceIds = new List<string> { "segment_000001" },
                        Confidence = 0.95,
                        Reason = "strong wall",
                        Parameters = new AiRevitParameters
                        {
                            CandidateId = "revit_segment_000001",
                            Category = "Wall",
                            RuleStatus = "strong_wall_candidate",
                            Revit = new RevitTarget
                            {
                                TargetCategory = "Walls",
                                TargetType = "Basic Wall",
                                Level = "Level 1"
                            },
                            Geometry = new RevitGeometry
                            {
                                Kind = "wall_centerline_from_box",
                                Centerline = new List<List<double>>
                                {
                                    new List<double> { 0, 0, 0 },
                                    new List<double> { 4, 0, 0 }
                                },
                                HeightM = 3,
                                ThicknessM = 0.2
                            },
                            Projection = new ProjectionPolicy
                            {
                                Mode = "project_centerline_to_wall_base_plane"
                            },
                            CoordinateStatus = new CoordinateStatus
                            {
                                Source = "project_transform_pending",
                                AllowLocalPlacementForDemo = true
                            }
                        }
                    }
                }
            };
        }
    }
}

