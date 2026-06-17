using ScanToBIMStudio.ScanToBim;
using System.Collections.Generic;

namespace ScanToBIMStudio.Tests
{
    internal static class RoomShellPlanFixture
    {
        public static AiRevitActionPlan CreatePlan()
        {
            var plan = new AiRevitActionPlan
            {
                SchemaVersion = "1.1",
                ArtifactType = "normalized_room_shell_plan",
                NeedsUserConfirmation = true,
                RoomId = "office_1",
                SourceActionPlan = "office_1_ai_revit_action_plan.json",
                SourceActionPlanIdentity = new string('a', 64),
                SourceReviewHandoff = "office_1_ai_revit_review.json",
                SourceReviewHandoffIdentity = new string('b', 64),
                CoordinateStatus = Coordinate(),
                EffectiveTolerances = new TopologyTolerances
                {
                    ClosureM = 0.05,
                    VerticalBoundM = 0.02
                },
                DominantSurfaces = new DominantSurfacePair
                {
                    FloorElevationM = 0,
                    CeilingElevationM = 3,
                    HeightM = 3,
                    ResolvedLevel = "Level 1"
                },
                Footprint = new RoomFootprint
                {
                    Kind = "orthogonal_four_sided",
                    ClosureGapM = 0,
                    Status = "valid",
                    Corners = new List<List<double>>
                    {
                        new List<double> { 0, 0 },
                        new List<double> { 5, 0 },
                        new List<double> { 5, 4 },
                        new List<double> { 0, 4 }
                    }
                }
            };
            plan.Actions.Add(Surface("floor", "create_floor"));
            plan.Actions.Add(Wall("south", approved: true, inferred: false));
            plan.Actions.Add(Wall("east", approved: true, inferred: false));
            plan.Actions.Add(Wall("north", approved: true, inferred: false));
            plan.Actions.Add(Wall("west", approved: false, inferred: true));
            plan.Actions.Add(Opening());
            plan.Actions.Add(Family());
            plan.Actions.Add(Surface("ceiling", "create_ceiling"));
            return plan;
        }

        public static CoordinateStatus Coordinate(
            double x = 0,
            double y = 0,
            double z = 0)
        {
            return new CoordinateStatus
            {
                Status = x == 0 && y == 0 && z == 0
                    ? "identity"
                    : "configured",
                Source = "fixture.scan.metadata.json",
                SourceKind = "matrix",
                MatrixIdentity = "fixture-matrix",
                LocalToProject = new List<double>
                {
                    1, 0, 0, x,
                    0, 1, 0, y,
                    0, 0, 1, z,
                    0, 0, 0, 1
                }
            };
        }

        public static AiRevitAction Column(string id = "column_01")
        {
            return new AiRevitAction
            {
                ActionId = id,
                Action = "create_column",
                SourceIds = new List<string> { "column_a", "column_b", "column_c" },
                Parameters = new AiRevitParameters
                {
                    Category = "StructuralColumn",
                    Revit = new RevitTarget
                    {
                        Level = "Level 1",
                        TargetType = "Rectangular Column"
                    },
                    Geometry = new RevitGeometry
                    {
                        Kind = "column",
                        Center = new List<double> { 1.15, 1.15, 0 },
                        BaseElevationM = 0,
                        TopElevationM = 3,
                        EstimatedSectionM = new List<double> { 0.28, 0.29 },
                        RoundedSectionM = new List<double> { 0.30, 0.30 }
                    },
                    Projection = new ProjectionPolicy
                    {
                        Mode = "project_column_to_level"
                    },
                    FamilyMatch = FamilyMatch("Column", 0.30, 0.30)
                }
            };
        }

        public static AiRevitAction Beam(string id = "beam_01")
        {
            return new AiRevitAction
            {
                ActionId = id,
                Action = "create_beam",
                SourceIds = new List<string> { "beam_a", "beam_b" },
                Parameters = new AiRevitParameters
                {
                    Category = "StructuralFraming",
                    Revit = new RevitTarget
                    {
                        Level = "Level 1",
                        TargetType = "Rectangular Beam"
                    },
                    Geometry = new RevitGeometry
                    {
                        Kind = "beam",
                        Centerline = new List<List<double>>
                        {
                            new List<double> { 0.5, 2, 2.9 },
                            new List<double> { 4.8, 2, 2.9 }
                        },
                        EstimatedSectionM = new List<double> { 0.20, 0.35 },
                        RoundedSectionM = new List<double> { 0.20, 0.35 }
                    },
                    Projection = new ProjectionPolicy
                    {
                        Mode = "project_beam_centerline"
                    },
                    FamilyMatch = FamilyMatch("Beam", 0.20, 0.35)
                }
            };
        }

        private static FamilyMatchDecision FamilyMatch(
            string category,
            double width,
            double height)
        {
            return new FamilyMatchDecision
            {
                Mode = "reuse_match_or_duplicate",
                RoundedTargetDimensionsM = new List<double> { width, height },
                GeneratedTypeName =
                    $"ScanToBIM_{category}_{width * 1000:0}x{height * 1000:0}mm",
                Status = "pending_revit_catalog"
            };
        }

        private static AiRevitAction Wall(
            string side,
            bool approved,
            bool inferred)
        {
            return new AiRevitAction
            {
                ActionId = "wall_" + side,
                Action = "create_wall",
                SourceIds = new List<string> { "wall_source_" + side },
                Parameters = new AiRevitParameters
                {
                    HostKey = "wall:" + side,
                    Provenance = inferred ? "inferred" : "normalized",
                    RequiredForClosure = true,
                    RuleStatus = inferred ? "inferred_shell_wall" : "normalized_shell_wall",
                    Approval = new InferenceApproval
                    {
                        Required = inferred,
                        State = approved ? "approved" : "pending"
                    },
                    Revit = new RevitTarget
                    {
                        Level = "Level 1",
                        TargetType = "Basic Wall"
                    },
                    Geometry = new RevitGeometry
                    {
                        Kind = "normalized_shell_wall",
                        HeightM = 3,
                        ThicknessM = 0.2,
                        LocationLine = "finish_face_interior",
                        ObservedFace = "interior_finish",
                        InteriorFaceNormal = side switch
                        {
                            "south" => new List<double> { 0, 1 },
                            "east" => new List<double> { -1, 0 },
                            "north" => new List<double> { 0, -1 },
                            "west" => new List<double> { 1, 0 },
                            _ => new List<double>()
                        },
                        Centerline = new List<List<double>>
                        {
                            new List<double> { 0, 0, 0 },
                            new List<double> { 5, 0, 0 }
                        }
                    },
                    Projection = new ProjectionPolicy
                    {
                        Mode = "use_normalized_wall_centerline"
                    }
                }
            };
        }

        private static AiRevitAction Opening()
        {
            return new AiRevitAction
            {
                ActionId = "opening_door",
                Action = "create_wall_opening",
                SourceIds = new List<string> { "door_source" },
                Parameters = new AiRevitParameters
                {
                    HostKey = "wall:east",
                    Provenance = "projected_open_leaf",
                    Approval = new InferenceApproval
                    {
                        Required = true,
                        State = "pending"
                    },
                    Opening = new OpeningGeometry
                    {
                        Kind = "door",
                        WidthM = 0.9,
                        HeightM = 2.1,
                        CornerPoints = new List<List<double>>
                        {
                            new List<double> { 5, 1, 0 },
                            new List<double> { 5, 1.9, 2.1 }
                        }
                    }
                }
            };
        }

        private static AiRevitAction Family()
        {
            return new AiRevitAction
            {
                ActionId = "family_door",
                Action = "place_hosted_family",
                SourceIds = new List<string> { "door_source" },
                Parameters = new AiRevitParameters
                {
                    HostKey = "wall:east",
                    OpeningActionId = "opening_door",
                    FamilyCategory = "Doors",
                    ExecutionState = "review_required"
                }
            };
        }

        private static AiRevitAction Surface(string id, string action)
        {
            return new AiRevitAction
            {
                ActionId = id,
                Action = action,
                SourceIds = new List<string> { id + "_source" },
                Parameters = new AiRevitParameters
                {
                    RuleStatus = "normalized_shell_surface",
                    Approval = new InferenceApproval
                    {
                        Required = false,
                        State = "approved"
                    },
                    Revit = new RevitTarget
                    {
                        Level = "Level 1",
                        TargetType = action == "create_floor"
                            ? "Generic Floor"
                            : "Generic Ceiling"
                    },
                    Geometry = new RevitGeometry
                    {
                        Kind = "normalized_horizontal_profile",
                        ObservedFace = action == "create_floor"
                            ? "top"
                            : "lower",
                        ElevationM = action == "create_floor" ? 0 : 3,
                        ProfileBounds = new ProfileBounds
                        {
                            Min = new List<double> { 0, 0, 0 },
                            Max = new List<double> { 5, 4, 3 }
                        }
                    },
                    Projection = new ProjectionPolicy
                    {
                        Mode = "project_profile_to_horizontal_plane"
                    }
                }
            };
        }
    }
}
