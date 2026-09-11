using System;
using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Kusto;

namespace FrontendService.Engine
{
    /// <summary>
    /// Result of importing a real cluster snapshot, carrying the reconstructed
    /// topology plus counters describing what was skipped or excluded.
    /// </summary>
    public class ClusterImportResult
    {
        /// <summary>The reconstructed cluster topology.</summary>
        public Cluster Cluster { get; set; } = new();

        /// <summary>Partitions read from the snapshot.</summary>
        public int TotalPartitions { get; set; }

        /// <summary>Distinct nodes reverse-aggregated from the replica records.</summary>
        public int TotalNodes { get; set; }

        /// <summary>Replicas read from the snapshot.</summary>
        public int TotalReplicas { get; set; }

        /// <summary>
        /// Partitions excluded from drill readiness scoring because they were already
        /// unavailable or being deleted at baseline.
        /// </summary>
        public int ExcludedPartitions { get; set; }

        /// <summary>Replicas that were not ready at baseline.</summary>
        public int NotReadyReplicas { get; set; }

        /// <summary>Distinct availability zones spanned by the imported nodes.</summary>
        public int DistinctAZs { get; set; }

        /// <summary>Distinct colos spanned by the imported nodes.</summary>
        public int DistinctColos { get; set; }

        /// <summary>Distinct rows spanned by the imported nodes.</summary>
        public int DistinctRows { get; set; }

        /// <summary>Newest source timestamp observed across the imported partitions.</summary>
        public DateTime? SnapshotTime { get; set; }

        /// <summary>Non-fatal problems encountered while mapping the snapshot.</summary>
        public List<string> Warnings { get; } = new();
    }

    /// <summary>
    /// Reconstructs a <see cref="Cluster"/> from a partition-level resiliency
    /// snapshot. Unlike <see cref="ClusterManifestImporter"/> this does not generate
    /// synthetic placements: replica positions are imported verbatim, and the node
    /// table is reverse-aggregated from the replica records, which carry the full
    /// physical placement of their host.
    /// </summary>
    public class KustoClusterImporter
    {
        /// <summary>
        /// Maps a partition snapshot result set into a cluster topology.
        /// </summary>
        /// <param name="clusterName">Cluster being imported, used as the cluster id.</param>
        /// <param name="resultSet">Rows from the partition resiliency snapshot.</param>
        /// <param name="maxPartitions">
        /// Upper bound on partitions to import; extra rows are skipped and reported
        /// as a warning. Non-positive values disable the limit.
        /// </param>
        public ClusterImportResult Import(
            string clusterName,
            KustoResultSet resultSet,
            int maxPartitions = 0)
        {
            if (resultSet is null)
            {
                throw new ArgumentNullException(nameof(resultSet));
            }

            var result = new ClusterImportResult();
            var cluster = result.Cluster;
            cluster.ClusterId = clusterName ?? string.Empty;

            // Nodes are shared by reference across replicas so that marking a node as
            // lost during failure injection is observed by every replica on it.
            var nodesByName = new Dictionary<string, Node>(StringComparer.OrdinalIgnoreCase);
            var seenPartitionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var row in resultSet.Rows)
            {
                if (maxPartitions > 0 && cluster.Partitions.Count >= maxPartitions)
                {
                    result.Warnings.Add(
                        $"Import truncated at {maxPartitions} partitions; the snapshot contains more.");
                    break;
                }

                var partitionId = row.String("PartitionId");
                if (string.IsNullOrEmpty(partitionId))
                {
                    result.Warnings.Add("Skipped a row with no PartitionId.");
                    continue;
                }

                // The upstream query should already deduplicate, but guard anyway so a
                // raw multi-snapshot export cannot silently double-count partitions.
                if (!seenPartitionIds.Add(partitionId))
                {
                    continue;
                }

                var partition = MapPartition(row, partitionId);
                MapReplicas(row, partition, nodesByName, result);

                cluster.Partitions.Add(partition);

                if (!partition.ParticipatesInDrill)
                {
                    result.ExcludedPartitions++;
                }

                var sourceTimestamp = row.DateTime("SnapshotTime") ?? row.DateTime("SourceTimestamp");
                if (sourceTimestamp is not null &&
                    (result.SnapshotTime is null || sourceTimestamp > result.SnapshotTime))
                {
                    result.SnapshotTime = sourceTimestamp;
                }
            }

            cluster.Nodes.AddRange(
                nodesByName.Values.OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase));

            result.TotalPartitions = cluster.Partitions.Count;
            result.TotalNodes = cluster.Nodes.Count;
            result.DistinctAZs = CountDistinct(cluster.Nodes.Select(n => n.AZ));
            result.DistinctColos = CountDistinct(cluster.Nodes.Select(n => n.Colo));
            result.DistinctRows = CountDistinct(cluster.Nodes.Select(n => n.Row));

            return result;
        }

        private static Partition MapPartition(KustoRow row, string partitionId)
        {
            var partitionStatus = SnapshotStatusParser.ParsePartitionStatus(row.String("PartitionStatus"));

            return new Partition
            {
                Id = partitionId,
                ServiceName = row.String("ServiceName"),
                OwnerAlias = row.String("OwnerAlias"),
                ServiceTreeServiceName = row.String("ServiceTreeServiceName"),
                TargetReplicaSetSize = row.Int("TargetReplicaSetSize"),
                MinReplicaSetSize = row.Int("MinReplicaSetSize"),
                QuorumSize = row.Int("QuorumSize"),
                Status = partitionStatus,
                IsBaselineAvailable = row.NullableBool("IsAvailable") ?? true,
                ImportedResilience = new ImportedResilience
                {
                    IsAZResilient = row.Bool("IsAZResilient"),
                    IsColoResilient = row.Bool("IsColoResilient"),
                    IsRowResilient = row.Bool("IsRowResilient"),
                    MaxInAnyAZ = row.Int("MaxInAnyAZ"),
                    MaxInAnyColo = row.Int("MaxInAnyColo"),
                    MaxInAnyRow = row.Int("MaxInAnyRow"),
                    TotalReadyReplicas = row.Int("TotalReadyReplicas")
                }
            };
        }

        private static void MapReplicas(
            KustoRow row,
            Partition partition,
            Dictionary<string, Node> nodesByName,
            ClusterImportResult result)
        {
            foreach (var bag in row.Bags("Replicas"))
            {
                var nodeName = bag.BagString("Node");
                if (string.IsNullOrEmpty(nodeName))
                {
                    result.Warnings.Add(
                        $"Partition {partition.Id} has a replica with no node name; skipped.");
                    continue;
                }

                var node = GetOrAddNode(nodesByName, nodeName, bag);
                var rawState = bag.BagString("State");
                var (replicaStatus, hostNodeStatus) = SnapshotStatusParser.ParseCompositeState(rawState);

                var replica = new Replica
                {
                    PartitionId = partition.Id,
                    ReplicaId = bag.BagString("ReplicaId"),
                    Node = node,
                    Role = SnapshotStatusParser.ParseReplicaRole(bag.BagString("Role")),
                    RawState = rawState,
                    Status = replicaStatus,
                    HostNodeStatus = hostNodeStatus
                };

                partition.Replicas.Add(replica);
                result.TotalReplicas++;

                if (!replica.IsBaselineReady)
                {
                    result.NotReadyReplicas++;
                }
            }
        }

        private static Node GetOrAddNode(
            Dictionary<string, Node> nodesByName,
            string nodeName,
            System.Text.Json.JsonElement bag)
        {
            if (nodesByName.TryGetValue(nodeName, out var existing))
            {
                return existing;
            }

            // IsLost is deliberately left false: it is owned by the failure injection
            // engine, so baseline production damage is never mistaken for drill impact.
            var node = new Node
            {
                Name = nodeName,
                AZ = bag.BagString("AZ"),
                Colo = bag.BagString("Colo"),
                Row = bag.BagString("Row"),
                NodeType = bag.BagString("NodeType")
            };

            nodesByName[nodeName] = node;
            return node;
        }

        private static int CountDistinct(IEnumerable<string> values) =>
            values.Where(v => !string.IsNullOrEmpty(v))
                  .Distinct(StringComparer.OrdinalIgnoreCase)
                  .Count();
    }
}
