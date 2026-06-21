using Autodesk.Revit.DB;
using System.Text.Json.Serialization;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class CreatedRevitElement
    {
        [JsonPropertyName("action_id")]
        public string ActionId { get; set; } = string.Empty;

        [JsonPropertyName("source_ids")]
        public List<string> SourceIds { get; set; } = new List<string>();

        [JsonPropertyName("canonical_action_id")]
        public string? CanonicalActionId { get; set; }

        [JsonPropertyName("superseded_action_ids")]
        public List<string> SupersededActionIds { get; set; } =
            new List<string>();

        [JsonPropertyName("element_id")]
        public long ElementId { get; set; }

        [JsonPropertyName("category")]
        public string Category { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;

        [JsonPropertyName("level")]
        public string Level { get; set; } = string.Empty;
    }

    public sealed class RevitElementCreationService
    {
        private readonly RevitProjectionService _projection = new RevitProjectionService();
        private readonly RevitSourceMetadataService _metadata = new RevitSourceMetadataService();

        public CreatedRevitElement Create(
            Document document,
            AiRevitAction action,
            string sourcePlan,
            string executionIdentity,
            AiRevitActionPlan? plan = null)
        {
            Level level = ResolveLevel(document, action.Parameters.Revit.Level);
            Element element;
            if (action.Action == "create_wall")
            {
                WallType type = RevitTypeResolutionService.Resolve<WallType>(
                    document,
                    action.Parameters.Revit.TargetType,
                    action.Action,
                    action.Parameters.Geometry.ThicknessM);
                double height = action.Parameters.Geometry.HeightM
                    ?? throw new InvalidOperationException("Wall height is required.");
                element = Wall.Create(
                    document,
                    plan?.IsNormalizedRoomShell == true
                        ? _projection.ProjectWall(
                            action,
                            plan.CoordinateStatus)
                        : _projection.ProjectWall(action),
                    type.Id,
                    level.Id,
                    RevitProjectionService.ToFeet(height),
                    RevitProjectionService.ToFeet(action.Parameters.Revit.BaseOffsetM),
                    false,
                    false);
                ApplyWallLocationLine((Wall)element, action);
            }
            else if (action.Action == "create_floor")
            {
                FloorType type = RevitTypeResolutionService.Resolve<FloorType>(
                    document,
                    action.Parameters.Revit.TargetType,
                    action.Action,
                    action.Parameters.Geometry.ThicknessM);
                element = Floor.Create(
                    document,
                    new List<CurveLoop>
                    {
                        plan?.IsNormalizedRoomShell == true
                            ? _projection.ProjectHorizontalProfile(
                                action,
                                plan.CoordinateStatus)
                            : _projection.ProjectHorizontalProfile(action)
                    },
                    type.Id,
                    level.Id);
                SetRequiredOffset(
                    element,
                    BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM,
                    action.Parameters.Revit.BaseOffsetM,
                    action.ActionId);
            }
            else if (action.Action == "create_ceiling")
            {
                CeilingType type = RevitTypeResolutionService.Resolve<CeilingType>(
                    document,
                    action.Parameters.Revit.TargetType,
                    action.Action,
                    action.Parameters.Geometry.ThicknessM);
                element = Ceiling.Create(
                    document,
                    new List<CurveLoop>
                    {
                        plan?.IsNormalizedRoomShell == true
                            ? _projection.ProjectHorizontalProfile(
                                action,
                                plan.CoordinateStatus)
                            : _projection.ProjectHorizontalProfile(action)
                    },
                    type.Id,
                    level.Id);
                SetRequiredOffset(
                    element,
                    BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM,
                    action.Parameters.Revit.BaseOffsetM,
                    action.ActionId);
            }
            else
            {
                throw new InvalidOperationException($"Action '{action.Action}' is not creatable.");
            }

            _metadata.Write(
                element,
                action,
                sourcePlan,
                executionIdentity,
                plan,
                plan?.SourceActionPlanIdentity);
            return Describe(element, action);
        }

        private static void SetRequiredOffset(
            Element element,
            BuiltInParameter parameterId,
            double offsetM,
            string actionId)
        {
            Parameter? parameter = element.get_Parameter(parameterId);
            if (parameter == null || parameter.IsReadOnly)
            {
                throw new InvalidOperationException(
                    $"{actionId}: the created element has no writable level offset.");
            }
            if (!parameter.Set(RevitProjectionService.ToFeet(offsetM)))
            {
                throw new InvalidOperationException(
                    $"{actionId}: Revit rejected the level offset.");
            }
        }

        private static void ApplyWallLocationLine(Wall wall, AiRevitAction action)
        {
            if (!string.Equals(
                    action.Parameters.Geometry.LocationLine,
                    "finish_face_interior",
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Parameter? parameter = wall.get_Parameter(BuiltInParameter.WALL_KEY_REF_PARAM);
            if (parameter == null || parameter.IsReadOnly)
            {
                return;
            }

            parameter.Set((int)WallLocationLine.FinishFaceInterior);
        }

        public static CreatedRevitElement Describe(
            Element element,
            AiRevitAction action)
        {
            return new CreatedRevitElement
            {
                ActionId = action.ActionId,
                SourceIds = new List<string>(action.SourceIds),
                CanonicalActionId = action.CanonicalActionId ?? action.ActionId,
                SupersededActionIds =
                    new List<string>(action.SupersededActionIds),
                ElementId = element.Id.Value,
                Category = action.Parameters.Category ?? action.Action,
                Type = action.Parameters.FamilyMatch.SelectedType ??
                       action.Parameters.Revit.TargetType ??
                       action.Parameters.RequestedType ??
                       string.Empty,
                Level = action.Parameters.Revit.Level ?? string.Empty
            };
        }

        public static Level ResolveLevel(Document document, string? name)
        {
            Level? match = new FilteredElementCollector(document)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            return match ?? throw new InvalidOperationException($"Level '{name}' was not found.");
        }
    }
}

