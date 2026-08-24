namespace ResilienceDrill.Models.Analysis
{
    /// <summary>
    /// Complete analysis of one drill: deterministic facts (blast radius, partition
    /// risk, layout findings) plus the analyst narrative built on top of them.
    /// </summary>
    public class DrillInsight
    {
        public string ReportId { get; set; } = string.Empty;

        public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;

        /// <summary>Topology the analysis was computed against.</summary>
        public string ClusterId { get; set; } = string.Empty;

        public int TotalNodes { get; set; }

        public int TotalPartitions { get; set; }

        /// <summary>
        /// Blast radius for every AZ / Colo / Row, sorted by severity
        /// (most impacted first). Answers "which domain hurts most".
        /// </summary>
        public List<DomainImpact> DomainImpacts { get; set; } = new();

        /// <summary>
        /// Per-partition risk after the simulated failure, sorted by risk
        /// (most at-risk first). Answers "which partitions break".
        /// </summary>
        public List<PartitionRisk> PartitionRisks { get; set; } = new();

        /// <summary>Structural layout problems, most severe first.</summary>
        public List<LayoutFinding> Findings { get; set; } = new();

        /// <summary>Overall layout score 0-100 derived from the findings.</summary>
        public int LayoutScore { get; set; }

        /// <summary>Diagnosis, recovery runbook and optimization advice.</summary>
        public AiAnalysis Analysis { get; set; } = new();
    }
}
