using System;
using PointCloudEngine.Bim;
using PointCloudEngine.IO;

namespace PointCloudEngine.Pipeline.Stages
{
    public sealed class BimExportStage : IPipelineStage
    {
        public string Name => "BIM export (IFC handoff)";

        public void Execute(PipelineContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (context.Config.ExportMode == ExportMode.Revit)
            {
                context.Logger.Info("  IFC export skipped: export mode is Revit only.");
                return;
            }

            if (context.SegmentFeatures == null || context.SegmentFeatures.Count == 0)
            {
                context.Logger.Info("  IFC export skipped: segment features are unavailable.");
                return;
            }

            if (context.SegmentClassifications == null || context.SegmentClassifications.Count == 0)
            {
                context.Logger.Info("  IFC export skipped: segment classifications are unavailable.");
                return;
            }

            BimExportResult result = BimExportCandidateBuilder.Build(context);
            context.BimHandoffPath ??= context.ResolveArtifactPath(ArtifactSchemas.BimHandoffSuffix);
            context.IfcExportPath ??= context.ResolveArtifactPath(ArtifactSchemas.IfcBuildingSuffix);

            IfcStepWriter.Write(context.IfcExportPath, result.Candidates, context.ArtifactBaseName);
            BimHandoffArtifactWriter.Write(context.BimHandoffPath, result, context.IfcExportPath);

            context.Logger.Info(
                $"  IFC export objects: {result.Candidates.Count:N0} final, {result.SkippedSegments.Count:N0} skipped");
            context.Logger.Info($"  Saved BIM handoff: {context.BimHandoffPath}");
            context.Logger.Info($"  Saved IFC model: {context.IfcExportPath}");
        }
    }
}
