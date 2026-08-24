using System;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Comprehensive drill report showing before/after readiness and impact
    /// </summary>
    public class DrillReport
    {
        /// <summary>
        /// Unique identifier for this report
        /// </summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>
        /// Timestamp when the simulation was run
        /// </summary>
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// The failure scenario that was simulated
        /// </summary>
        public FailureRequest FailureScenario { get; set; } = null!;

        /// <summary>
        /// Readiness before the failure
        /// </summary>
        public double BeforeReadinessPercent { get; set; }

        /// <summary>
        /// Readiness after the failure
        /// </summary>
        public double AfterReadinessPercent { get; set; }

        /// <summary>
        /// Detailed readiness result after failure
        /// </summary>
        public ReadinessResult AfterReadiness { get; set; } = null!;

        /// <summary>
        /// Nodes affected by the failure
        /// </summary>
        public AffectedResult AffectedResources { get; set; } = null!;

        /// <summary>
        /// Total partitions affected
        /// </summary>
        public int ImpactedPartitions { get; set; }

        /// <summary>
        /// Resilience scope analysis
        /// </summary>
        public ResilienceScope? ResilienceAnalysis { get; set; }

        /// <summary>
        /// Deterministic blast-radius / partition-risk / layout analysis plus the
        /// analyst narrative. Null until analysis is requested for this drill.
        /// </summary>
        public Analysis.DrillInsight? Insight { get; set; }
    }
}
