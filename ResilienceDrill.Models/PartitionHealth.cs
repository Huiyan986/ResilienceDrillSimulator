namespace ResilienceDrill.Models
{
    /// <summary>
    /// Health status of a single partition
    /// </summary>
    public enum PartitionHealthStatus
    {
        /// <summary>
        /// Partition has primary and quorum of replicas
        /// </summary>
        Healthy,

        /// <summary>
        /// Partition lost its primary but has replicas
        /// </summary>
        NoPrimary,

        /// <summary>
        /// Partition lost quorum (majority of replicas lost)
        /// </summary>
        QuorumLost
    }

    /// <summary>
    /// Health assessment for a single partition
    /// </summary>
    public class PartitionHealth
    {
        /// <summary>
        /// Partition identifier
        /// </summary>
        public string PartitionId { get; set; } = string.Empty;

        /// <summary>
        /// Service name
        /// </summary>
        public string ServiceName { get; set; } = string.Empty;

        /// <summary>
        /// Health status
        /// </summary>
        public PartitionHealthStatus Status { get; set; }

        /// <summary>
        /// Total replicas
        /// </summary>
        public int TotalReplicas { get; set; }

        /// <summary>
        /// Lost replicas count
        /// </summary>
        public int LostReplicas { get; set; }

        /// <summary>
        /// Has primary replica
        /// </summary>
        public bool HasPrimary { get; set; }
    }
}
