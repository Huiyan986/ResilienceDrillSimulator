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
        QuorumLost,

        /// <summary>
        /// Partition still has a primary and enough replicas for read quorum, but
        /// the number of contributing replicas has fallen below the configured
        /// <see cref="Partition.MinReplicaSetSize"/>. Service Fabric refuses writes
        /// in this state, so the partition is degraded to read-only rather than
        /// healthy. Only evaluated when the source snapshot supplied a
        /// MinReplicaSetSize; synthetic topologies never reach this state.
        /// </summary>
        /// <remarks>
        /// Deliberately appended last so the existing numeric values (0/1/2) used by
        /// the TypeScript client stay stable.
        /// </remarks>
        WriteQuorumAtRisk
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

        /// <summary>
        /// Replicas still contributing to quorum after the drill.
        /// </summary>
        public int AliveReplicas { get; set; }

        /// <summary>
        /// Quorum size actually used for this assessment. Mirrors
        /// <see cref="Partition.EffectiveQuorumSize"/> so a report can explain why a
        /// partition was classified the way it was.
        /// </summary>
        public int EffectiveQuorumSize { get; set; }

        /// <summary>
        /// Minimum replica set size used for the write-quorum check. Zero when the
        /// source did not supply one, in which case the check was skipped.
        /// </summary>
        public int MinReplicaSetSize { get; set; }
    }
}
