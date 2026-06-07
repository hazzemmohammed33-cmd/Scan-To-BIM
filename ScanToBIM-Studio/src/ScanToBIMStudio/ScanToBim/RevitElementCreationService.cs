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
            string executionIdentity)
        {
            Level level = ResolveLevel(document, action.Parameters.Revit.Level);
            Element element;
            if (action.Action == "create_wall")
            {
                WallType type = RevitTypeResolutionService.Resolve<WallType>(
                    document,
                    action.Parameters.Revit.TargetType,
                    action.Action);
                double height = action.Parameters.Geometry.HeightM
                    ?? throw new InvalidOperationException("Wall height is required.");
                element = Wall.Create(
                    document,
                    _projection.ProjectWall(action),
                    type.Id,
                    level.Id,
                    RevitProjectionService.ToFeet(height),
                    RevitProjectionService.ToFeet(action.Parameters.Revit.BaseOffsetM),
                    false,
                    false);
            }
            else if (action.Action == "create_floor")
            {
                FloorType type = RevitTypeResolutionService.Resolve<FloorType>(
                    document,
                    action.Parameters.Revit.TargetType,
                    action.Action);
                element = Floor.Create(
                    document,
                    new List<CurveLoop> { _projection.ProjectHorizontalProfile(action) },
                    type.Id,
                    level.Id);
            }
            else if (action.Action == "create_ceiling")
            {
                CeilingType type = RevitTypeResolutionService.Resolve<CeilingType>(
                    document,
                    action.Parameters.Revit.TargetType,
                    action.Action);
                element = Ceiling.Create(
                    document,
                    new List<CurveLoop> { _projection.ProjectHorizontalProfile(action) },
                    type.Id,
                    level.Id);
            }
            else
            {
                throw new InvalidOperationException($"Action '{action.Action}' is not creatable.");
            }

            _metadata.Write(element, action, sourcePlan, executionIdentity);
            return new CreatedRevitElement
            {
                ActionId = action.ActionId,
                SourceIds = new List<string>(action.SourceIds),
                ElementId = element.Id.Value,
                Category = action.Parameters.Category ?? action.Action,
                Type = action.Parameters.Revit.TargetType ?? string.Empty,
                Level = action.Parameters.Revit.Level ?? string.Empty
            };
        }

        private static Level ResolveLevel(Document document, string? name)
        {
            Level? match = new FilteredElementCollector(document)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            return match ?? throw new InvalidOperationException($"Level '{name}' was not found.");
        }
    }
}

