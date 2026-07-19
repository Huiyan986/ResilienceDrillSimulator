using System.Collections.Generic;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Result of a failure injection operation
    /// </summary>
    public class AffectedResult
    {
        /// <summary>
        /// Nodes that were marked as lost
        /// </summary>
        public List<string> AffectedNodes { get; set; } = new();

        /// <summary>
        /// Replicas that were affected (lost)
        /// </summary>
        public List<string> AffectedReplicas { get; set; } = new();
    }
}
