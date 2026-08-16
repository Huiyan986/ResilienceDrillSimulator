using System;
using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Engine.Placement
{
    /// <summary>
    /// Places a partition's replicas on randomly selected nodes.
    /// A seeded <see cref="System.Random"/> can be injected for deterministic tests.
    /// </summary>
    public sealed class RandomPlacementStrategy : IReplicaPlacementStrategy
    {
        private readonly Random _random;

        public RandomPlacementStrategy() : this(new Random())
        {
        }

        public RandomPlacementStrategy(Random random)
        {
            _random = random;
        }

        public PlacementStrategy Strategy => PlacementStrategy.Random;

        public IReadOnlyList<Node> SelectNodes(IReadOnlyList<Node> nodes, int replicaCount, int partitionIndex = 0)
        {
            if (nodes.Count == 0 || replicaCount <= 0)
            {
                return new List<Node>();
            }

            var take = Math.Min(replicaCount, nodes.Count);
            // partitionIndex participates in the shuffle so different partitions pick
            // different nodes (random placement already spreads across the cluster).
            return nodes
                .OrderBy(n => _random.Next() ^ (partitionIndex * 397) ^ n.Name.GetHashCode())
                .Take(take)
                .ToList();
        }
    }
}
