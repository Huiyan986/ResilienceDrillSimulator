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
    }
}
