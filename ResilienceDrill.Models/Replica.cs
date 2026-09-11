namespace ResilienceDrill.Models
{
    /// <summary>
    /// Represents a replica of a partition on a specific node
    /// </summary>
    public class Replica
    {
        /// <summary>
        /// The partition this replica belongs to
        /// </summary>
        public string PartitionId { get; set; } = string.Empty;

        /// <summary>
        /// Service Fabric replica identifier. Only populated for imported clusters.
        /// </summary>
        public string ReplicaId { get; set; } = string.Empty;

        /// <summary>
        /// Raw composite state string as reported by the source snapshot,
        /// for example "Ready Up". Preserved verbatim for diagnostics.
        /// </summary>
        public string RawState { get; set; } = string.Empty;

        /// <summary>
        /// The node hosting this replica
        /// </summary>
        public Node Node { get; set; } = null!;

        /// <summary>
        /// The role of this replica (Primary or Secondary)
        /// </summary>
        public ReplicaRole Role { get; set; }

        /// <summary>
        /// Baseline replica status from the source snapshot. <see cref="ReplicaStatus.Unknown"/>
        /// for synthetic topologies, which are treated as fully healthy at baseline.
        /// </summary>
        public ReplicaStatus Status { get; set; } = ReplicaStatus.Unknown;

        /// <summary>
        /// Baseline status of the hosting node from the source snapshot. Informational
        /// only: it never drives the simulation, because <see cref="Node.IsLost"/> is
        /// owned exclusively by the failure injection engine.
        /// </summary>
        public NodeStatus HostNodeStatus { get; set; } = NodeStatus.Unknown;

        /// <summary>
        /// Convenience property: returns true if this is the primary replica
        /// </summary>
        public bool IsPrimary => Role == ReplicaRole.Primary;

        /// <summary>
        /// Indicates if this replica is lost (its node is lost)
        /// </summary>
        public bool IsLost => Node.IsLost;

        /// <summary>
        /// Whether the replica was already contributing to quorum before any failure
        /// was injected. Synthetic replicas (status <see cref="ReplicaStatus.Unknown"/>)
        /// are considered ready so existing behaviour is unchanged.
        /// </summary>
        public bool IsBaselineReady => Status == ReplicaStatus.Unknown || Status == ReplicaStatus.Ready;

        /// <summary>
        /// Whether the replica counts toward quorum right now: it must have been
        /// ready at baseline and must not have been killed by the drill.
        /// </summary>
        public bool IsContributing => IsBaselineReady && !IsLost;
    }
}
