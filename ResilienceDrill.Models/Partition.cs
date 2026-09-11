using System.Collections.Generic;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Represents a partition with its replicas distributed across nodes
    /// </summary>
    public class Partition
    {
        /// <summary>
        /// Unique identifier for the partition
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// The service this partition belongs to
        /// </summary>
        public string ServiceName { get; set; } = string.Empty;

        /// <summary>
        /// All replicas of this partition
        /// </summary>
        public List<Replica> Replicas { get; set; } = new();

        /// <summary>
        /// Target replica count for this partition
        /// </summary>
        public int TargetReplicaSetSize { get; set; } = 3;

        /// <summary>
        /// Minimum replica set size configured for this partition.
        /// Zero when unknown (synthetic topologies).
        /// </summary>
        public int MinReplicaSetSize { get; set; }

        /// <summary>
        /// Authoritative quorum size for this partition as reported by the source
        /// snapshot. Zero when unknown, in which case quorum is derived from
        /// <see cref="TargetReplicaSetSize"/>.
        /// </summary>
        public int QuorumSize { get; set; }

        /// <summary>
        /// Owning alias for the service, used to group drill findings by owner.
        /// </summary>
        public string OwnerAlias { get; set; } = string.Empty;

        /// <summary>
        /// ServiceTree service name owning this partition.
        /// </summary>
        public string ServiceTreeServiceName { get; set; } = string.Empty;

        /// <summary>
        /// Baseline partition status from the source snapshot.
        /// <see cref="PartitionStatus.Unknown"/> for synthetic topologies.
        /// </summary>
        public PartitionStatus Status { get; set; } = PartitionStatus.Unknown;

        /// <summary>
        /// Whether the partition was available at baseline, before any failure was
        /// injected. Imported partitions that were already unavailable in production
        /// are excluded from drill readiness math and reported separately.
        /// </summary>
        public bool IsBaselineAvailable { get; set; } = true;

        /// <summary>
        /// Whether this partition should participate in drill readiness scoring.
        /// Partitions being deleted or already unavailable in production are excluded
        /// so that pre-existing damage is not attributed to the drill.
        /// </summary>
        public bool ParticipatesInDrill => IsBaselineAvailable && Status != PartitionStatus.Deleting;

        /// <summary>
        /// Upstream resilience verdicts, populated only for imported partitions.
        /// Used to validate the engine against ground truth; never used as input.
        /// </summary>
        public ImportedResilience? ImportedResilience { get; set; }

        /// <summary>
        /// Effective quorum size: the authoritative <see cref="QuorumSize"/> when the
        /// source provided one, otherwise the classic majority of the target replica
        /// set size used by synthetic topologies.
        /// </summary>
        public int EffectiveQuorumSize =>
            QuorumSize > 0 ? QuorumSize : (TargetReplicaSetSize / 2) + 1;
    }
}
