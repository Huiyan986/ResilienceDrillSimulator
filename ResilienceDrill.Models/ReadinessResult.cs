using System.Collections.Generic;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Overall readiness assessment for the cluster
    /// </summary>
    public class ReadinessResult
    {
        /// <summary>
        /// Number of healthy partitions (primary + quorum)
        /// </summary>
        public int HealthyPartitions { get; set; }

        /// <summary>
        /// Number of partitions without a primary
        /// </summary>
        public int NoPrimaryPartitions { get; set; }

        /// <summary>
        /// Number of partitions with quorum loss
        /// </summary>
        public int QuorumLostPartitions { get; set; }

        /// <summary>
        /// Number of partitions that still serve reads but have dropped below their
        /// configured minimum replica set size, so Service Fabric refuses writes.
        /// These are deliberately NOT counted as healthy: a read-only partition is a
        /// real customer impact even though it retains a primary and read quorum.
        /// </summary>
        public int WriteQuorumAtRiskPartitions { get; set; }

        /// <summary>
        /// Total partitions participating in the drill. Partitions that were already
        /// unavailable or being deleted at baseline are not counted here.
        /// </summary>
        public int TotalPartitions { get; set; }

        /// <summary>
        /// Partitions excluded from scoring because they were already unavailable or
        /// being deleted in production before the drill was injected. Reported so
        /// pre-existing damage is visible without being attributed to the drill.
        /// </summary>
        public int ExcludedPartitions { get; set; }

        /// <summary>
        /// Readiness percentage (0-100)
        /// Calculated as: (HealthyPartitions / TotalPartitions) * 100
        /// </summary>
        public double ReadinessPercent { get; set; }

        /// <summary>
        /// Detailed health for each partition
        /// </summary>
        public List<PartitionHealth> PartitionHealthDetails { get; set; } = new();
    }
}
