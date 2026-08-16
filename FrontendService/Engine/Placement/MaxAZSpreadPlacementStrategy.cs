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

        public IReadOnlyList<Node> SelectNodes(IReadOnlyList<Node> nodes, int replicaCount, int partitionIndex = 0)
        {
            if (nodes.Count == 0 || replicaCount <= 0)
            {
                return new List<Node>();
            }

            // Group nodes by AZ, then interleave one node per AZ per pass so the
            // ordering alternates AZs: [AZ1n1, AZ2n1, AZ3n1, AZ1n2, AZ2n2, ...].
            var azLists = nodes
                .GroupBy(n => n.AZ)
                .Select(g => g.ToList())
                .ToList();

            var ordered = new List<Node>(nodes.Count);
            var maxLen = azLists.Max(l => l.Count);
            for (var pass = 0; pass < maxLen; pass++)
            {
                foreach (var list in azLists)
                {
                    if (pass < list.Count)
                    {
                        ordered.Add(list[pass]);
                    }
                }
            }

            // Rotate the interleaved ordering by the partition index so each partition
            // starts on a different AZ/node — this spreads primaries across the cluster
            // and ensures every AZ/Colo/Row eventually hosts replicas.
            var count = ordered.Count;
            var take = Math.Min(replicaCount, count);
            var start = ((partitionIndex % count) + count) % count;

            var result = new List<Node>(take);
            for (var k = 0; k < take; k++)
            {
                result.Add(ordered[(start + k) % count]);
            }

            return result;
        }
    }
}
