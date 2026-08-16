using System.Collections.Generic;
using ResilienceDrill.Models;

namespace FrontendService.Engine.Placement
{
    /// <summary>
    /// Selects which nodes host a single partition's replicas when building a
    /// topology from a <see cref="ClusterSpec"/>. Implemented per algorithmic
    /// <see cref="PlacementStrategy"/> (Manual is handled directly by the builder).
    /// </summary>
    public interface IReplicaPlacementStrategy
    {
        /// <summary>
        /// The strategy this implementation handles.
        /// </summary>
        PlacementStrategy Strategy { get; }

        /// <summary>
        /// Selects nodes for one partition's replicas.
        /// The first returned node is the primary; the rest are secondaries.
        /// </summary>
        /// <param name="nodes">Candidate nodes (the full cluster node set).</param>
        /// <param name="replicaCount">Desired replica count (target replica set size).</param>
        /// <param name="partitionIndex">
        /// Zero-based index of the partition being placed. Implementations rotate their
        /// selection by this value so consecutive partitions spread their replicas
        /// (and primaries) across the whole cluster instead of concentrating on the
        /// same nodes. Defaults to 0 (no rotation).
        /// </param>
        /// <returns>
        /// The chosen nodes in replica order. When <paramref name="replicaCount"/>
        /// exceeds the number of available nodes, the result is capped to the
        /// available nodes (graceful degradation).
        /// </returns>
        IReadOnlyList<Node> SelectNodes(IReadOnlyList<Node> nodes, int replicaCount, int partitionIndex = 0);
    }
}
