using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine.Placement
{
    /// <summary>
    /// Packs a partition's replicas into as few Colos as possible. Consecutive
    /// partitions are packed into different Colos (rotated by partition index) so the
    /// replicas cover the whole cluster instead of piling into one Colo.
    /// </summary>
    public sealed class PackByColoPlacementStrategy : IReplicaPlacementStrategy
    {
        public PlacementStrategy Strategy => PlacementStrategy.PackByColo;

        public IReadOnlyList<Node> SelectNodes(IReadOnlyList<Node> nodes, int replicaCount, int partitionIndex = 0)
        {
            if (nodes.Count == 0 || replicaCount <= 0)
            {
                return new List<Node>();
            }

            // Colo groups, largest first. Rotate which Colo is filled first by the
            // partition index so different partitions pack into different Colos.
            var coloGroups = nodes
                .GroupBy(n => n.Colo)
                .OrderByDescending(g => g.Count())
                .Select(g => g.ToList())
                .ToList();

            var coloCount = coloGroups.Count;
            var rotation = ((partitionIndex % coloCount) + coloCount) % coloCount;

            var result = new List<Node>();
            for (var offset = 0; offset < coloCount && result.Count < replicaCount; offset++)
            {
                var group = coloGroups[(rotation + offset) % coloCount];
                foreach (var node in group)
                {
                    if (result.Count >= replicaCount)
                    {
                        break;
                    }
                    result.Add(node);
                }
            }

            return result;
        }
    }
}
