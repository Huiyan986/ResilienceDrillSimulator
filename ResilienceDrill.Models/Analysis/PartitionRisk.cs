namespace ResilienceDrill.Models.Analysis
{
    /// <summary>
    /// Per-partition risk assessment in the post-failure cluster state.
    /// </summary>
    public class PartitionRisk
    {
        public string PartitionId { get; set; } = string.Empty;

        public string ServiceName { get; set; } = string.Empty;

        /// <summary>Health status of this partition after the simulated failure.</summary>
        public PartitionHealthStatus Status { get; set; }

        public int TargetReplicaSetSize { get; set; }

        /// <summary>Replicas actually placed (may be below target if under-replicated).</summary>
        public int PlacedReplicas { get; set; }

        /// <summary>Replicas still alive after the simulated failure.</summary>
        public int AliveReplicas { get; set; }

        /// <summary>Write quorum size: TargetReplicaSetSize / 2 + 1.</summary>
        public int QuorumSize { get; set; }

        /// <summary>
        /// AliveReplicas - QuorumSize. Zero means the partition survives but cannot
        /// tolerate one more replica loss; negative means quorum is already lost.
        /// </summary>
        public int QuorumMargin { get; set; }

        public bool HasPrimary { get; set; }

        /// <summary>
        /// The single remaining fault domain that would take this partition below
        /// quorum if it were lost next (null when no single domain can do that).
        /// </summary>
        public FaultDimension? NextWeakestDimension { get; set; }

        /// <summary>The instance name of <see cref="NextWeakestDimension"/>.</summary>
        public string? NextWeakestDomain { get; set; }

        /// <summary>
        /// Largest number of *surviving* replicas of this partition sharing a single
        /// domain, across all dimensions. High concentration = correlated failure risk.
        /// </summary>
        public int MaxSurvivingConcentration { get; set; }

        public RiskLevel RiskLevel { get; set; }

        /// <summary>Short human-readable justification for the assigned risk level.</summary>
        public string Reason { get; set; } = string.Empty;
    }
}
