using System.Collections.Generic;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Represents the entire Service Fabric cluster with nodes and partitions
    /// </summary>
    public class Cluster
    {
        /// <summary>
        /// Cluster identifier
        /// </summary>
        public string ClusterId { get; set; } = "ResilienceDrillCluster";

        /// <summary>
        /// All nodes in the cluster
        /// </summary>
        public List<Node> Nodes { get; set; } = new();

        /// <summary>
        /// All partitions with their replica placements
        /// </summary>
        public List<Partition> Partitions { get; set; } = new();
    }
}
