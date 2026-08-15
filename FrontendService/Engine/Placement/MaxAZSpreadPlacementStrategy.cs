using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine.Placement
{
    /// <summary>
    /// Spreads a partition's replicas across as many distinct AZs as possible using
    /// round-robin selection (one node per AZ per pass). Maximizes AZ-level resilience.
    /// The first selected node (from the first AZ) becomes the primary.
    /// </summary>
    public sealed class MaxAZSpreadPlacementStrategy : IReplicaPlacementStrategy
    {
        public PlacementStrategy Strategy => PlacementStrategy.MaxAZSpread;

        public IReadOnlyList<Node> SelectNodes(IReadOnlyList<Node> nodes, int replicaCount)
        {
            if (nodes.Count == 0 || replicaCount <= 0)
            {
                return new List<Node>();
            }

            // One queue per AZ so we can take a node from each AZ in turn.
            var azQueues = nodes
                .GroupBy(n => n.AZ)
                .Select(g => new Queue<Node>(g))
                .ToList();

            var result = new List<Node>();
            while (result.Count < replicaCount && azQueues.Any(q => q.Count > 0))
            {
                foreach (var queue in azQueues)
                {
                    if (result.Count >= replicaCount)
                    {
                        break;
                    }
                    if (queue.Count > 0)
                    {
                        result.Add(queue.Dequeue());
                    }
                }
            }

            return result;
        }
    }
}
