namespace ResilienceDrill.Models
{
    /// <summary>
    /// Represents the role of a replica in a partition
    /// </summary>
    public enum ReplicaRole
    {
        /// <summary>
        /// Primary replica (write operations)
        /// </summary>
        Primary,

        /// <summary>
        /// Secondary replica (read operations)
        /// </summary>
        Secondary
    }
}
