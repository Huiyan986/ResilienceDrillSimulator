namespace ResilienceDrill.Models
{
    /// <summary>
    /// Represents a node in the cluster with physical placement information
    /// </summary>
    public class Node
    {
        /// <summary>
        /// Unique identifier for the node
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Availability Zone where the node is located
        /// </summary>
        public string AZ { get; set; } = string.Empty;

        /// <summary>
        /// Colocation where the node is located
        /// </summary>
        public string Colo { get; set; } = string.Empty;

        /// <summary>
        /// Row in the datacenter where the node is located
        /// </summary>
        public string Row { get; set; } = string.Empty;

        /// <summary>
        /// Service Fabric node type (placement is scoped per node type).
        /// Empty for synthetic topologies.
        /// </summary>
        public string NodeType { get; set; } = string.Empty;

        /// <summary>
        /// Indicates if this node is currently marked as lost due to a failure simulation.
        /// This flag is owned exclusively by the failure injection engine; baseline
        /// production damage of an imported cluster is never represented here.
        /// </summary>
        public bool IsLost { get; set; }
    }
}
