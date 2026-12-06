using System.Collections.Generic;
using System.Linq;

namespace ResilienceDrill.Models
{
    /// <summary>
    /// Builds and clones the demonstration cluster topology.
    /// Shared by <c>FrontendService</c>'s in-memory provider and the
    /// stateful <c>ClusterStoreService</c> seed logic so both agree on the
    /// same 12-node / 8-partition sample topology.
    /// </summary>
    public static class SampleClusterFactory
    {
        /// <summary>
        /// Builds a sample cluster with multiple AZs, Colos, Rows, and partitions.
        /// </summary>
        public static Cluster BuildSampleCluster()
        {
            var cluster = new Cluster
            {
                ClusterId = "ResilienceDrillCluster-Sample"
            };

            // Build nodes across 3 AZs, 2 Colos, 4 Rows
            var nodeDefinitions = new[]
            {
                ("Node-01", "AZ1", "Colo-East", "Row-A"),
                ("Node-02", "AZ1", "Colo-East", "Row-A"),
                ("Node-03", "AZ1", "Colo-East", "Row-B"),
                ("Node-04", "AZ1", "Colo-East", "Row-B"),
                ("Node-05", "AZ2", "Colo-East", "Row-C"),
                ("Node-06", "AZ2", "Colo-East", "Row-C"),
                ("Node-07", "AZ2", "Colo-East", "Row-D"),
                ("Node-08", "AZ2", "Colo-East", "Row-D"),
                ("Node-09", "AZ3", "Colo-West", "Row-A"),
                ("Node-10", "AZ3", "Colo-West", "Row-A"),
                ("Node-11", "AZ3", "Colo-West", "Row-B"),
                ("Node-12", "AZ3", "Colo-West", "Row-B"),
            };

            foreach (var (name, az, colo, row) in nodeDefinitions)
            {
                cluster.Nodes.Add(new Node
                {
                    Name = name,
                    AZ = az,
                    Colo = colo,
                    Row = row,
                    IsLost = false
                });
            }

            cluster.Partitions.Add(CreatePartition("Partition-01", "ServiceA",
                cluster.Nodes, new[] { ("Node-01", true), ("Node-05", false), ("Node-09", false) }));
            cluster.Partitions.Add(CreatePartition("Partition-02", "ServiceA",
                cluster.Nodes, new[] { ("Node-02", true), ("Node-06", false), ("Node-10", false) }));
            cluster.Partitions.Add(CreatePartition("Partition-03", "ServiceB",
                cluster.Nodes, new[] { ("Node-03", true), ("Node-07", false), ("Node-11", false) }));
            cluster.Partitions.Add(CreatePartition("Partition-04", "ServiceB",
                cluster.Nodes, new[] { ("Node-04", true), ("Node-08", false), ("Node-12", false) }));
            cluster.Partitions.Add(CreatePartition("Partition-05", "ServiceC",
                cluster.Nodes, new[] { ("Node-05", true), ("Node-01", false), ("Node-09", false) }));
            cluster.Partitions.Add(CreatePartition("Partition-06", "ServiceC",
                cluster.Nodes, new[] { ("Node-06", true), ("Node-02", false), ("Node-10", false) }));
            cluster.Partitions.Add(CreatePartition("Partition-07", "ServiceD",
                cluster.Nodes, new[] { ("Node-07", true), ("Node-03", false), ("Node-11", false) }));
            cluster.Partitions.Add(CreatePartition("Partition-08", "ServiceD",
                cluster.Nodes, new[] { ("Node-09", true), ("Node-01", false), ("Node-05", false) }));

            return cluster;
        }

        /// <summary>
        /// Creates a deep copy of the cluster (all nodes reset to healthy).
        /// </summary>
        public static Cluster CloneCluster(Cluster source)
        {
            var clone = new Cluster
            {
                ClusterId = source.ClusterId
            };

            var nodeMap = new Dictionary<string, Node>();
            foreach (var node in source.Nodes)
            {
                var clonedNode = new Node
                {
                    Name = node.Name,
                    AZ = node.AZ,
                    Colo = node.Colo,
                    Row = node.Row,
                    IsLost = false // Always start healthy
                };
                clone.Nodes.Add(clonedNode);
                nodeMap[node.Name] = clonedNode;
            }

            foreach (var partition in source.Partitions)
            {
                var clonedPartition = new Partition
                {
                    Id = partition.Id,
                    ServiceName = partition.ServiceName,
                    TargetReplicaSetSize = partition.TargetReplicaSetSize,
                    // Preserve quorum metadata so imported clusters keep their
                    // authoritative sizes across a clone.
                    MinReplicaSetSize = partition.MinReplicaSetSize,
                    QuorumSize = partition.QuorumSize,
                    Status = partition.Status,
                    IsBaselineAvailable = partition.IsBaselineAvailable
                };

                foreach (var replica in partition.Replicas)
                {
                    clonedPartition.Replicas.Add(new Replica
                    {
                        PartitionId = replica.PartitionId,
                        Node = nodeMap[replica.Node.Name],
                        Role = replica.Role
                    });
                }

                clone.Partitions.Add(clonedPartition);
            }

            return clone;
        }

        private static Partition CreatePartition(string id, string serviceName, List<Node> allNodes, (string nodeName, bool isPrimary)[] replicaPlacement)
        {
            var partition = new Partition
            {
                Id = id,
                ServiceName = serviceName,
                TargetReplicaSetSize = replicaPlacement.Length
            };

            foreach (var (nodeName, isPrimary) in replicaPlacement)
            {
                var node = allNodes.First(n => n.Name == nodeName);
                partition.Replicas.Add(new Replica
                {
                    PartitionId = id,
                    Node = node,
                    Role = isPrimary ? ReplicaRole.Primary : ReplicaRole.Secondary
                });
            }

            return partition;
        }
    }
}
