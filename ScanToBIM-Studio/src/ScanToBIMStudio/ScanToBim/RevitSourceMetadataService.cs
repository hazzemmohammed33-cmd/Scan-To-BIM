using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitMetadataException : InvalidOperationException
    {
        public RevitMetadataException(string code, string message)
            : base(message)
        {
            Code = code;
        }

        public string Code { get; }
    }

    public sealed class RevitSourceMetadataService
    {
        public static readonly Guid SchemaGuid =
            new Guid("efc17d67-574d-4a1d-96fe-5262c9088edc");

        private const string SchemaName = "ScanToBimElementAuditV2";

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
            builder.AddSimpleField("ActionId", typeof(string));
            builder.AddSimpleField("ActionType", typeof(string));
            builder.AddSimpleField("CandidateId", typeof(string));
            builder.AddArrayField("SourceSegmentIds", typeof(string));
            builder.AddSimpleField("Confidence", typeof(string));
            builder.AddSimpleField("Reason", typeof(string));
            return builder.Finish();
        }

        public void Write(
            Element element,
            AiRevitAction action,
            string sourcePlan,
            string executionIdentity)
        {
            Schema schema = EnsureSchema();
            var entity = new Entity(schema);
            entity.Set(schema.GetField("SchemaVersion"), "1.0");
            entity.Set(schema.GetField("ExecutionIdentity"), executionIdentity);
            entity.Set(schema.GetField("SourceActionPlan"), sourcePlan);
            entity.Set(schema.GetField("ActionId"), action.ActionId);
            entity.Set(schema.GetField("ActionType"), action.Action);
            entity.Set(
                schema.GetField("CandidateId"),
                action.Parameters.CandidateId ?? string.Empty);
            entity.Set<IList<string>>(
                schema.GetField("SourceSegmentIds"),
                action.SourceIds);
            entity.Set(
                schema.GetField("Confidence"),
                FormatConfidence(action.Confidence));
            entity.Set(schema.GetField("Reason"), action.Reason);
            element.SetEntity(entity);

            string summary = BuildCommentsSummary(action, executionIdentity);
            Parameter? comments = element.get_Parameter(
                BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
            ValidateCommentsParameter(
                comments != null,
                comments?.IsReadOnly ?? false);
            if (!comments!.Set(summary))
            {
                throw new RevitMetadataException(
                    "comments_write_failed",
                    "Built-in Comments parameter rejected the audit summary.");
            }
        }

        public static void ValidateCommentsParameter(
            bool parameterExists,
            bool isReadOnly)
        {
            if (!parameterExists)
            {
                throw new RevitMetadataException(
                    "comments_missing",
                    "Built-in Comments parameter is missing.");
            }
            if (isReadOnly)
            {
                throw new RevitMetadataException(
                    "comments_read_only",
                    "Built-in Comments parameter is read-only.");
            }
        }

        public static string BuildCommentsSummary(
            AiRevitAction action,
            string executionIdentity)
        {
            string identityPrefix = executionIdentity.Length <= 12
                ? executionIdentity
                : executionIdentity.Substring(0, 12);
            return string.Join(
                " | ",
                $"ScanToBIM action={action.ActionId}/{action.Action}",
                $"candidate={action.Parameters.CandidateId}",
                $"sources={string.Join(",", action.SourceIds)}",
                $"confidence={action.Confidence:0.###}",
                $"run={identityPrefix}");
        }

        public static string FormatConfidence(double confidence)
        {
            return confidence.ToString(
                "0.################",
                System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

