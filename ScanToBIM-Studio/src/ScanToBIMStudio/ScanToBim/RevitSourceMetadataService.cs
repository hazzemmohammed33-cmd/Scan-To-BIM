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
        public static readonly Guid TopologySchemaGuid =
            new Guid("3f3f5974-a2f4-40d8-91c9-a89e6fcb7784");
        public static readonly Guid TopologySchemaV4Guid =
            new Guid("a60d59ea-4f01-4ff0-b290-6eb7cf6659c1");

        private const string SchemaName = "ScanToBimElementAuditV2";
        private const string TopologySchemaName = "ScanToBimElementAuditV3";
        private const string TopologySchemaV4Name = "ScanToBimElementAuditV4";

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

        public bool Write(
            Element element,
            AiRevitAction action,
            string sourcePlan,
            string executionIdentity,
            AiRevitActionPlan? plan = null,
            string? sourcePlanIdentity = null)
        {
            bool useV4 =
                plan?.IsNormalizedRoomShell == true &&
                string.Equals(plan.SchemaVersion, "1.1", StringComparison.Ordinal);
            Schema schema = useV4
                ? EnsureTopologySchemaV4()
                : plan?.IsNormalizedRoomShell == true
                    ? EnsureTopologySchema()
                : EnsureSchema();
            var entity = new Entity(schema);
            entity.Set(
                schema.GetField("SchemaVersion"),
                useV4
                    ? "4.0"
                    : plan?.IsNormalizedRoomShell == true ? "3.0" : "1.0");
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
            if (plan?.IsNormalizedRoomShell == true)
            {
                entity.Set(schema.GetField("RoomId"), plan.RoomId ?? string.Empty);
                entity.Set(
                    schema.GetField("HostKey"),
                    action.Parameters.HostKey ?? string.Empty);
                entity.Set(
                    schema.GetField("Provenance"),
                    action.Parameters.Provenance ?? string.Empty);
                entity.Set(
                    schema.GetField("ApprovalState"),
                    action.Parameters.Approval.State);
                entity.Set(
                    schema.GetField("SourcePlanIdentity"),
                    sourcePlanIdentity ?? plan.SourceActionPlanIdentity ?? string.Empty);
                entity.Set(
                    schema.GetField("SnapshotIdentity"),
                    executionIdentity);
                if (useV4)
                {
                    entity.Set(
                        schema.GetField("TransformIdentity"),
                        plan.CoordinateStatus.MatrixIdentity ?? string.Empty);
                    entity.Set(
                        schema.GetField("CanonicalActionId"),
                        action.CanonicalActionId ?? action.ActionId);
                    entity.Set<IList<string>>(
                        schema.GetField("SupersededActionIds"),
                        action.SupersededActionIds);
                    entity.Set(
                        schema.GetField("TypeRealization"),
                        action.Parameters.FamilyMatch.Realization ?? string.Empty);
                    entity.Set(
                        schema.GetField("DimensionAudit"),
                        BuildDimensionAudit(action));
                }
            }
            element.SetEntity(entity);

            string summary = BuildCommentsSummary(action, executionIdentity);
            Parameter? comments = element.get_Parameter(
                BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
            if (!CanWriteCommentsParameter(
                comments != null,
                comments?.IsReadOnly ?? false))
            {
                return false;
            }
            return comments!.Set(summary);
        }

        public Schema EnsureTopologySchema()
        {
            Schema? schema = Schema.Lookup(TopologySchemaGuid);
            if (schema != null)
            {
                return schema;
            }
            var builder = new SchemaBuilder(TopologySchemaGuid);
            builder.SetSchemaName(TopologySchemaName);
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
            builder.AddSimpleField("RoomId", typeof(string));
            builder.AddSimpleField("HostKey", typeof(string));
            builder.AddSimpleField("Provenance", typeof(string));
            builder.AddSimpleField("ApprovalState", typeof(string));
            builder.AddSimpleField("SourcePlanIdentity", typeof(string));
            builder.AddSimpleField("SnapshotIdentity", typeof(string));
            return builder.Finish();
        }

        public Schema EnsureTopologySchemaV4()
        {
            Schema? schema = Schema.Lookup(TopologySchemaV4Guid);
            if (schema != null)
            {
                return schema;
            }
            var builder = new SchemaBuilder(TopologySchemaV4Guid);
            builder.SetSchemaName(TopologySchemaV4Name);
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
            builder.AddSimpleField("RoomId", typeof(string));
            builder.AddSimpleField("HostKey", typeof(string));
            builder.AddSimpleField("Provenance", typeof(string));
            builder.AddSimpleField("ApprovalState", typeof(string));
            builder.AddSimpleField("SourcePlanIdentity", typeof(string));
            builder.AddSimpleField("SnapshotIdentity", typeof(string));
            builder.AddSimpleField("TransformIdentity", typeof(string));
            builder.AddSimpleField("CanonicalActionId", typeof(string));
            builder.AddArrayField("SupersededActionIds", typeof(string));
            builder.AddSimpleField("TypeRealization", typeof(string));
            builder.AddSimpleField("DimensionAudit", typeof(string));
            return builder.Finish();
        }

        public static bool CanWriteCommentsParameter(
            bool parameterExists,
            bool isReadOnly)
        {
            return parameterExists && !isReadOnly;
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
                $"provenance={action.Parameters.Provenance}",
                $"host={action.Parameters.HostKey}",
                $"canonical={action.CanonicalActionId ?? action.ActionId}",
                $"run={identityPrefix}");
        }

        public static string BuildDimensionAudit(AiRevitAction action)
        {
            FamilyMatchDecision match = action.Parameters.FamilyMatch;
            return string.Join(
                ";",
                $"estimated={string.Join(",", match.EstimatedDimensionsM)}",
                $"rounded={string.Join(",", match.RoundedTargetDimensionsM)}",
                $"actual={string.Join(",", match.ActualDimensionsM)}",
                $"generated={match.GeneratedTypeName}");
        }

        public static string FormatConfidence(double confidence)
        {
            return confidence.ToString(
                "0.################",
                System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

