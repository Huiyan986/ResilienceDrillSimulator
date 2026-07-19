using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Data
{
    /// <summary>
    /// Provides an in-memory sample cluster for demonstration and testing
    /// </summary>
    public class SampleClusterProvider
    {
        private readonly Cluster _sampleCluster;

        public SampleClusterProvider()
        {
            _sampleCluster = BuildSampleCluster();
        }

        /// <summary>
        /// Gets a fresh copy of the sample cluster (with all nodes healthy)
        /// </summary>
        public Cluster GetCluster()
        {
            // Return a deep copy so each simulation starts fresh
            return CloneCluster(_sampleCluster);
        }

        /// <summary>
        /// Builds a sample cluster with multiple AZs, Colos, Rows, and partitions
        /// </summary>
        private static Cluster BuildSampleCluster()
        {
            var cluster = new Cluster
            {
                ClusterId = "ResilienceDrillCluster-Sample"
            };

            // Build nodes across 3 AZs, 2 Colos, 4 Rows
            var nodeDefinitions = new[]
            {
                // AZ1, Colo-East
                ("Node-01", "AZ1", "Colo-East", "Row-A"),
                ("Node-02", "AZ1", "Colo-East", "Row-A"),
                ("Node-03", "AZ1", "Colo-East", "Row-B"),
                ("Node-04", "AZ1", "Colo-East", "Row-B"),
                // AZ2, Colo-East
                ("Node-05", "AZ2", "Colo-East", "Row-C"),
                ("Node-06", "AZ2", "Colo-East", "Row-C"),
                ("Node-07", "AZ2", "Colo-East", "Row-D"),
                ("Node-08", "AZ2", "Colo-East", "Row-D"),
                // AZ3, Colo-West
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

            // Create partitions with replicas distributed across nodes
            // Partition 1: Primary on Node-01 (AZ1), Secondaries on Node-05 (AZ2) and Node-09 (AZ3)
            cluster.Partitions.Add(CreatePartition("Partition-01", "ServiceA", 
                cluster.Nodes, new[] { ("Node-01", true), ("Node-05", false), ("Node-09", false) }));

            // Partition 2: Primary on Node-02 (AZ1), Secondaries on Node-06 (AZ2) and Node-10 (AZ3)
            cluster.Partitions.Add(CreatePartition("Partition-02", "ServiceA", 
                cluster.Nodes, new[] { ("Node-02", true), ("Node-06", false), ("Node-10", false) }));

            // Partition 3: Primary on Node-03 (AZ1), Secondaries on Node-07 (AZ2) and Node-11 (AZ3)
            cluster.Partitions.Add(CreatePartition("Partition-03", "ServiceB", 
                cluster.Nodes, new[] { ("Node-03", true), ("Node-07", false), ("Node-11", false) }));

            // Partition 4: Primary on Node-04 (AZ1), Secondaries on Node-08 (AZ2) and Node-12 (AZ3)
            cluster.Partitions.Add(CreatePartition("Partition-04", "ServiceB", 
                cluster.Nodes, new[] { ("Node-04", true), ("Node-08", false), ("Node-12", false) }));

            // Partition 5: Primary on Node-05 (AZ2), Secondaries on Node-01 (AZ1) and Node-09 (AZ3)
            cluster.Partitions.Add(CreatePartition("Partition-05", "ServiceC", 
                cluster.Nodes, new[] { ("Node-05", true), ("Node-01", false), ("Node-09", false) }));

            // Partition 6: Primary on Node-06 (AZ2), Secondaries on Node-02 (AZ1) and Node-10 (AZ3)
            cluster.Partitions.Add(CreatePartition("Partition-06", "ServiceC", 
                cluster.Nodes, new[] { ("Node-06", true), ("Node-02", false), ("Node-10", false) }));

            // Partition 7: Primary on Node-07 (AZ2), Secondaries on Node-03 (AZ1) and Node-11 (AZ3)
            cluster.Partitions.Add(CreatePartition("Partition-07", "ServiceD", 
                cluster.Nodes, new[] { ("Node-07", true), ("Node-03", false), ("Node-11", false) }));

            // Partition 8: Primary on Node-09 (AZ3), Secondaries on Node-01 (AZ1) and Node-05 (AZ2)
            cluster.Partitions.Add(CreatePartition("Partition-08", "ServiceD", 
                cluster.Nodes, new[] { ("Node-09", true), ("Node-01", false), ("Node-05", false) }));

            return cluster;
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

        /// <summary>
        /// Creates a deep copy of the cluster (all nodes reset to healthy)
        /// </summary>
        private static Cluster CloneCluster(Cluster source)
        {
            var clone = new Cluster
            {
                ClusterId = source.ClusterId
            };

            // Clone nodes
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

            // Clone partitions and replicas
            foreach (var partition in source.Partitions)
            {
                var clonedPartition = new Partition
                {
                    Id = partition.Id,
                    ServiceName = partition.ServiceName,
                    TargetReplicaSetSize = partition.TargetReplicaSetSize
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
    }
}
