using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitExecutionLedgerRecord
    {
        public string ExecutionIdentity { get; set; } = string.Empty;
        public string SourceActionPlan { get; set; } = string.Empty;
        public string CompletedUtc { get; set; } = string.Empty;
        public List<string> CreatedElementIds { get; set; } = new List<string>();
        public List<string> ActionIds { get; set; } = new List<string>();
    }

    public sealed class RevitExecutionLedgerService
    {
        public static readonly Guid SchemaGuid =
            new Guid("a8adab56-31dc-41e2-bf47-e81f35cc54f4");

        private const string SchemaName = "ScanToBimExecutionLedgerV1";

        public Schema EnsureSchema()
        {
            Schema? schema = Schema.Lookup(SchemaGuid);
            if (schema != null)
            {
                return schema;
            }

            var builder = new SchemaBuilder(SchemaGuid);
            builder.SetSchemaName(SchemaName);
            builder.SetReadAccessLevel(AccessLevel.Public);
            builder.SetWriteAccessLevel(AccessLevel.Public);
            builder.AddSimpleField("SchemaVersion", typeof(string));
            builder.AddSimpleField("ExecutionIdentity", typeof(string));
            builder.AddSimpleField("SourceActionPlan", typeof(string));
            builder.AddSimpleField("CompletedUtc", typeof(string));
            builder.AddArrayField("CreatedElementIds", typeof(string));
            builder.AddArrayField("ActionIds", typeof(string));
            return builder.Finish();
        }

        public bool HasSuccessfulExecution(Document document, string executionIdentity)
        {
            Schema schema = EnsureSchema();
            Field identityField = schema.GetField("ExecutionIdentity");
            return new FilteredElementCollector(document)
                .OfClass(typeof(DataStorage))
                .Cast<DataStorage>()
                .Select(item => item.GetEntity(schema))
                .Where(item => item.IsValid())
                .Any(item => item.Get<string>(identityField) == executionIdentity);
        }

        public static RevitExecutionLedgerRecord CreateRecord(
            string executionIdentity,
            string sourceActionPlan,
            IReadOnlyCollection<CreatedRevitElement> createdElements,
            DateTime completedUtc)
        {
            return new RevitExecutionLedgerRecord
            {
                ExecutionIdentity = executionIdentity,
                SourceActionPlan = sourceActionPlan,
                CompletedUtc = completedUtc.ToUniversalTime().ToString("O"),
                CreatedElementIds = createdElements
                    .Select(item => item.ElementId.ToString())
                    .ToList(),
                ActionIds = createdElements
                    .Select(item => item.ActionId)
                    .ToList()
            };
        }

        public static bool ContainsIdentity(
            IEnumerable<RevitExecutionLedgerRecord> records,
            string executionIdentity)
        {
            return records.Any(
                item => item.ExecutionIdentity == executionIdentity);
        }

        public void RecordSuccessfulExecution(
            Document document,
            string executionIdentity,
            string sourceActionPlan,
            IReadOnlyCollection<CreatedRevitElement> createdElements)
        {
            Schema schema = EnsureSchema();
            RevitExecutionLedgerRecord record = CreateRecord(
                executionIdentity,
                sourceActionPlan,
                createdElements,
                DateTime.UtcNow);
            var entity = new Entity(schema);
            entity.Set(schema.GetField("SchemaVersion"), "1.0");
            entity.Set(schema.GetField("ExecutionIdentity"), record.ExecutionIdentity);
            entity.Set(schema.GetField("SourceActionPlan"), record.SourceActionPlan);
            entity.Set(schema.GetField("CompletedUtc"), record.CompletedUtc);
            entity.Set<IList<string>>(
                schema.GetField("CreatedElementIds"),
                record.CreatedElementIds);
            entity.Set<IList<string>>(
                schema.GetField("ActionIds"),
                record.ActionIds);

            DataStorage storage = DataStorage.Create(document);
            storage.Name = "ScanToBIM " + executionIdentity.Substring(0, 12);
            storage.SetEntity(entity);
        }
    }
}

