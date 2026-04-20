using System;
using System.Collections.Generic;
using PointCloudEngine.Features;
using PointCloudEngine.IO;
using PointCloudEngine.Models;

namespace PointCloudEngine.Pipeline.Stages
{
    public sealed class PcaFeatureExtractionStage : IPipelineStage
    {
        private readonly ISegmentFeatureExtractor? _featureExtractorOverride;

        public PcaFeatureExtractionStage()
        {
        }

        public PcaFeatureExtractionStage(ISegmentFeatureExtractor featureExtractor)
        {
            _featureExtractorOverride = featureExtractor ?? throw new ArgumentNullException(nameof(featureExtractor));
        }

        public string Name => "PCA feature preparation";

        public void Execute(PipelineContext context)
        {
            if (!context.Config.FeatureExtraction.EnablePcaFeatureExtraction)
            {
                context.Logger.Info("  PCA feature extraction disabled by configuration.");
                return;
            }

            List<SegmentCluster> segments = context.Segments
                ?? throw new InvalidOperationException("Segments are required before PCA feature extraction.");

            ISegmentFeatureExtractor featureExtractor = _featureExtractorOverride
                ?? new PcaFeatureExtractor(context.Config.FeatureExtraction.ParallelizePca);

            context.Logger.Info($"  Extractor: {featureExtractor.Name}");
            context.Logger.Info($"  Parallel mode: {(context.Config.FeatureExtraction.ParallelizePca ? "enabled" : "disabled")}");
            context.Logger.Info($"  Input segments: {segments.Count:N0}");

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            IReadOnlyList<SegmentFeatures> features = featureExtractor.Extract(segments);
            stopwatch.Stop();

            context.SegmentFeatures = features;

            context.Logger.Info($"  Feature rows: {features.Count:N0}");
            context.Logger.Info("  Descriptors: linearity, planarity, sphericity, omnivariance, anisotropy, surface variation, verticality");
            context.Logger.Info($"  Time: {stopwatch.ElapsedMilliseconds} ms");

            if (context.Config.OutputArtifacts.WriteFeatureCsv)
            {
                string artifactPath = context.ResolveArtifactPath("segment_features.csv");
                SegmentFeatureCsvWriter.Write(artifactPath, features);
                context.Logger.Info($"  Saved segment features: {artifactPath}");
            }
        }
    }
}
