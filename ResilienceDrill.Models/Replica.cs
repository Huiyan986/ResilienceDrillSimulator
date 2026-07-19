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
        /// The node hosting this replica
        /// </summary>
        public Node Node { get; set; } = null!;

        /// <summary>
        /// The role of this replica (Primary or Secondary)
        /// </summary>
        public ReplicaRole Role { get; set; }

        /// <summary>
        /// Convenience property: returns true if this is the primary replica
        /// </summary>
        public bool IsPrimary => Role == ReplicaRole.Primary;

        /// <summary>
        /// Indicates if this replica is lost (its node is lost)
        /// </summary>
        public bool IsLost => Node.IsLost;
    }
}
