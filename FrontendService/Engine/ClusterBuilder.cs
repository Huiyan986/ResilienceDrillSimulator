using System.Collections.Generic;
using System.Linq;
using FrontendService.Engine.Placement;
using ResilienceDrill.Models;

namespace FrontendService.Engine
{
    /// <summary>
    /// Builds a concrete <see cref="Cluster"/> topology from a user-supplied
    /// <see cref="ClusterSpec"/>: generates nodes by dimension, merges explicit
    /// node overrides, then creates partitions and places their replicas using
    /// the configured <see cref="PlacementStrategy"/> (or manual assignment).
    /// The engine layer downstream is unchanged and consumes the produced Cluster.
    /// </summary>
    public class ClusterBuilder
    {
        private readonly IReadOnlyDictionary<PlacementStrategy, IReplicaPlacementStrategy> _strategies;

        public ClusterBuilder(IEnumerable<IReplicaPlacementStrategy> strategies)
        {
            _strategies = strategies.ToDictionary(s => s.Strategy);
        }

        /// <summary>
        /// Builds the cluster described by <paramref name="spec"/>.
        /// Assumes the spec has already passed validation.
        /// </summary>
        public Cluster Build(ClusterSpec spec)
        {
            var cluster = new Cluster
            {
                ClusterId = string.IsNullOrWhiteSpace(spec.ClusterId)
                    ? (string.IsNullOrWhiteSpace(spec.Name) ? "CustomCluster" : spec.Name)
                    : spec.ClusterId!
            };

            var nodes = GenerateNodes(spec);
            cluster.Nodes.AddRange(nodes);

            var nodeByName = cluster.Nodes.ToDictionary(n => n.Name);

            foreach (var app in spec.Applications)
            {
                var effectiveStrategy = app.Strategy ?? spec.DefaultStrategy;

                for (int i = 1; i <= app.PartitionCount; i++)
                {
                    var partitionId = $"{app.ServiceName}-P{i:D2}";
                    var partition = new Partition
                    {
                        Id = partitionId,
                        ServiceName = app.ServiceName,
                        TargetReplicaSetSize = app.TargetReplicaSetSize,
                        // Synthetic topologies have no authoritative value. The classic
                        // majority is used so the write-quorum check can never be
                        // stricter than the read-quorum check, keeping generated
                        // clusters on the original healthy/no-primary/quorum-lost
                        // outcomes.
                        MinReplicaSetSize = (app.TargetReplicaSetSize + 1) / 2
                    };

                    var placedNodes = PlaceReplicas(
                        effectiveStrategy, app, partitionId,
                        cluster.Nodes, nodeByName, app.TargetReplicaSetSize, i - 1);

                    for (int r = 0; r < placedNodes.Count; r++)
                    {
                        partition.Replicas.Add(new Replica
                        {
                            PartitionId = partitionId,
                            Node = placedNodes[r],
                            Role = r == 0 ? ReplicaRole.Primary : ReplicaRole.Secondary
                        });
                    }

                    cluster.Partitions.Add(partition);
                }
            }

            return cluster;
        }

        /// <summary>
        /// Generates nodes from the dimension groups, then merges explicit-node
        /// overrides (matched by name; new names are appended).
        /// </summary>
        private static List<Node> GenerateNodes(ClusterSpec spec)
        {
            var nodes = new List<Node>();
            var byName = new Dictionary<string, Node>();
            var prefixCounters = new Dictionary<string, int>();

            foreach (var group in spec.NodeGroups)
            {
                var prefix = string.IsNullOrWhiteSpace(group.NamePrefix)
                    ? $"{group.AZ}-{group.Colo}-{group.Row}"
                    : group.NamePrefix!;

                for (int i = 0; i < group.Count; i++)
                {
                    prefixCounters.TryGetValue(prefix, out var seq);
                    seq++;
                    prefixCounters[prefix] = seq;

                    var node = new Node
                    {
                        Name = $"{prefix}-{seq:D2}",
                        AZ = group.AZ,
                        Colo = group.Colo,
                        Row = group.Row,
                        IsLost = false
                    };

                    nodes.Add(node);
                    byName[node.Name] = node;
                }
            }

            // Merge explicit nodes: override placement of an existing name, or append.
            foreach (var explicitNode in spec.ExplicitNodes)
            {
                if (byName.TryGetValue(explicitNode.Name, out var existing))
                {
                    existing.AZ = explicitNode.AZ;
                    existing.Colo = explicitNode.Colo;
                    existing.Row = explicitNode.Row;
                    existing.IsLost = false;
                }
                else
                {
                    var node = new Node
                    {
                        Name = explicitNode.Name,
                        AZ = explicitNode.AZ,
                        Colo = explicitNode.Colo,
                        Row = explicitNode.Row,
                        IsLost = false
                    };
                    nodes.Add(node);
                    byName[node.Name] = node;
                }
            }

            return nodes;
        }

        /// <summary>
        /// Resolves the nodes hosting a partition's replicas. Manual placement uses
        /// the explicit per-partition assignment; otherwise the algorithmic strategy
        /// runs. Falls back to MaxAZSpread if a strategy is somehow unavailable, and
        /// to the default strategy when a manual placement is missing/empty.
        /// </summary>
        private IReadOnlyList<Node> PlaceReplicas(
            PlacementStrategy strategy,
            AppSpec app,
            string partitionId,
            IReadOnlyList<Node> allNodes,
            IReadOnlyDictionary<string, Node> nodeByName,
            int replicaCount,
            int partitionIndex)
        {
            if (strategy == PlacementStrategy.Manual)
            {
                var manual = app.ManualPlacements
                    .FirstOrDefault(m => m.PartitionId == partitionId);

                if (manual != null && manual.NodeNames.Count > 0)
                {
                    var resolved = manual.NodeNames
                        .Where(nodeByName.ContainsKey)
                        .Select(name => nodeByName[name])
                        .ToList();

                    if (resolved.Count > 0)
                    {
                        return resolved;
                    }
                }

                // Manual data missing/invalid for this partition — degrade to spread.
                return ResolveStrategy(PlacementStrategy.MaxAZSpread)
                    .SelectNodes(allNodes, replicaCount, partitionIndex);
            }

            return ResolveStrategy(strategy).SelectNodes(allNodes, replicaCount, partitionIndex);
        }

        private IReplicaPlacementStrategy ResolveStrategy(PlacementStrategy strategy)
        {
            if (_strategies.TryGetValue(strategy, out var impl))
            {
                return impl;
            }
            // Guaranteed fallback so the builder never throws on placement.
            return _strategies[PlacementStrategy.MaxAZSpread];
        }
    }
}
