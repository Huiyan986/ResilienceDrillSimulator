using System.Collections.Generic;
using System.Linq;
using ResilienceDrill.Models;

namespace FrontendService.Tests;

/// <summary>Builds small, deterministic clusters for precise unit-test assertions.</summary>
internal static class TestClusterFactory
{
    /// <summary>Single partition: Primary in AZ1, Secondaries in AZ2/AZ3. Quorum = 2.</summary>
    public static Cluster SinglePartitionThreeAZ()
    {
        var n1 = new Node { Name = "N1", AZ = "AZ1", Colo = "Colo1", Row = "RowA" };
        var n2 = new Node { Name = "N2", AZ = "AZ2", Colo = "Colo2", Row = "RowB" };
        var n3 = new Node { Name = "N3", AZ = "AZ3", Colo = "Colo3", Row = "RowC" };

        var partition = new Partition
        {
            Id = "P1",
            ServiceName = "SvcA",
            TargetReplicaSetSize = 3,
            Replicas = new List<Replica>
            {
                new() { PartitionId = "P1", Node = n1, Role = ReplicaRole.Primary },
                new() { PartitionId = "P1", Node = n2, Role = ReplicaRole.Secondary },
                new() { PartitionId = "P1", Node = n3, Role = ReplicaRole.Secondary },
            }
        };

        return new Cluster
        {
            ClusterId = "test-3az",
            Nodes = new List<Node> { n1, n2, n3 },
            Partitions = new List<Partition> { partition }
        };
    }

    /// <summary>Nodes only, no partitions — trivially resilient to every scope.</summary>
    public static Cluster NodesOnlyNoPartitions()
    {
        return new Cluster
        {
            ClusterId = "test-nopart",
            Nodes = new List<Node>
            {
                new() { Name = "A", AZ = "AZ1", Colo = "Colo1", Row = "RowA" },
                new() { Name = "B", AZ = "AZ2", Colo = "Colo2", Row = "RowB" },
                new() { Name = "C", AZ = "AZ3", Colo = "Colo3", Row = "RowC" },
            },
            Partitions = new List<Partition>()
        };
    }

    public static PartitionHealth Health(this ReadinessResult result, string partitionId)
        => result.PartitionHealthDetails.Single(p => p.PartitionId == partitionId);
}