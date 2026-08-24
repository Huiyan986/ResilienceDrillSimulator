using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Engine.Analysis
{
    /// <summary>
    /// Composes the deterministic half of a <see cref="DrillInsight"/>:
    /// blast radius per fault domain, per-partition risk and layout findings.
    /// The narrative (<see cref="DrillInsight.Analysis"/>) is filled in afterwards
    /// by an <c>IDrillAnalyst</c>.
    /// </summary>
    public class DrillInsightBuilder
    {
        private readonly BlastRadiusAnalyzer _blastRadiusAnalyzer;
        private readonly PartitionRiskAnalyzer _partitionRiskAnalyzer;
        private readonly PlacementQualityAnalyzer _placementQualityAnalyzer;

        public DrillInsightBuilder(
            BlastRadiusAnalyzer blastRadiusAnalyzer,
            PartitionRiskAnalyzer partitionRiskAnalyzer,
            PlacementQualityAnalyzer placementQualityAnalyzer)
        {
            _blastRadiusAnalyzer = blastRadiusAnalyzer;
            _partitionRiskAnalyzer = partitionRiskAnalyzer;
            _placementQualityAnalyzer = placementQualityAnalyzer;
        }

        /// <param name="reportId">Report the insight belongs to.</param>
        /// <param name="baseline">Healthy topology (no failure applied).</param>
        /// <param name="postFailureCluster">Same topology with the drill's failure injected.</param>
        public DrillInsight BuildFacts(string reportId, Cluster baseline, Cluster postFailureCluster)
        {
            var domainImpacts = _blastRadiusAnalyzer.Analyze(baseline);
            var partitionRisks = _partitionRiskAnalyzer.Analyze(postFailureCluster);
            var findings = _placementQualityAnalyzer.Analyze(baseline, domainImpacts);

            return new DrillInsight
            {
                ReportId = reportId,
                GeneratedAtUtc = DateTime.UtcNow,
                ClusterId = baseline.ClusterId,
                TotalNodes = baseline.Nodes.Count,
                TotalPartitions = baseline.Partitions.Count,
                DomainImpacts = domainImpacts,
                PartitionRisks = partitionRisks,
                Findings = findings,
                LayoutScore = _placementQualityAnalyzer.ComputeScore(findings)
            };
        }
    }
}
