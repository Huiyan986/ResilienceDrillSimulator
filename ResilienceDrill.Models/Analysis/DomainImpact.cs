namespace ResilienceDrill.Models.Analysis
{
    /// <summary>
    /// Blast radius of losing one single fault domain instance (one AZ, Colo or Row).
    /// Every number here is computed deterministically by the analysis engine — the
    /// AI layer only interprets these facts, it never derives them.
    /// </summary>
    public class DomainImpact
    {
        /// <summary>Which placement dimension this instance belongs to.</summary>
        public FaultDimension Dimension { get; set; }

        /// <summary>The instance name, e.g. "AZ1" / "Colo-East" / "Row-A".</summary>
        public string Value { get; set; } = string.Empty;

        /// <summary>Nodes that live in this domain.</summary>
        public int NodesInDomain { get; set; }

        /// <summary>Replicas hosted on nodes in this domain.</summary>
        public int ReplicasInDomain { get; set; }

        /// <summary>Primary replicas hosted on nodes in this domain.</summary>
        public int PrimariesInDomain { get; set; }

        /// <summary>Partitions that have at least one replica in this domain.</summary>
        public int PartitionsTouched { get; set; }

        /// <summary>Partitions that would lose their primary if this domain is lost.</summary>
        public int PartitionsNoPrimary { get; set; }

        /// <summary>Partitions that would lose quorum if this domain is lost.</summary>
        public int PartitionsQuorumLost { get; set; }

        /// <summary>
        /// Partitions that would keep serving reads but stop accepting writes if this
        /// domain is lost (dropped below MinReplicaSetSize).
        /// </summary>
        public int PartitionsWriteQuorumAtRisk { get; set; }

        /// <summary>Cluster readiness (%) remaining if this domain is lost.</summary>
        public double ReadinessAfterPercent { get; set; }

        /// <summary>
        /// True when losing this single domain drops readiness below 100% —
        /// i.e. the domain is a single point of failure.
        /// </summary>
        public bool IsSinglePointOfFailure { get; set; }

        /// <summary>
        /// Partitions rendered unhealthy (NoPrimary + QuorumLost + WriteQuorumAtRisk)
        /// by losing this domain. Used to rank "which domain hurts most". Read-only
        /// degradation counts as impact because writes are refused.
        /// </summary>
        public int ImpactedPartitions =>
            PartitionsNoPrimary + PartitionsQuorumLost + PartitionsWriteQuorumAtRisk;
    }
}
