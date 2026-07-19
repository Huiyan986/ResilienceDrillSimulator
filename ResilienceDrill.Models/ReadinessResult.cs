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
        /// Total partitions
        /// </summary>
        public int TotalPartitions { get; set; }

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
