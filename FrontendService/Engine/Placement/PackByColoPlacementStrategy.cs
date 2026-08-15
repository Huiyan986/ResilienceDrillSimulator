using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine.Placement
{
    /// <summary>
    /// Packs a partition's replicas into as few Colos as possible, filling the
    /// largest Colo first. Lower cross-Colo latency but weaker Colo-level resilience.
    /// </summary>
    public sealed class PackByColoPlacementStrategy : IReplicaPlacementStrategy
    {
        public PlacementStrategy Strategy => PlacementStrategy.PackByColo;

        public IReadOnlyList<Node> SelectNodes(IReadOnlyList<Node> nodes, int replicaCount)
        {
            if (nodes.Count == 0 || replicaCount <= 0)
            {
                return new List<Node>();
            }

            // Fill the largest Colo first, then spill over into the next largest.
            var coloGroups = nodes
                .GroupBy(n => n.Colo)
                .OrderByDescending(g => g.Count());

            var result = new List<Node>();
            foreach (var group in coloGroups)
            {
                foreach (var node in group)
                {
                    if (result.Count >= replicaCount)
                    {
                        break;
                    }
                    result.Add(node);
                }
                if (result.Count >= replicaCount)
                {
                    break;
                }
            }

            return result;
        }
    }
}
