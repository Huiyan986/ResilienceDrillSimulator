// FrontendService.Tests/Unit/ClusterBuilderTests.cs
using System.Collections.Generic;
using System.Linq;
using FrontendService.Engine;
using FrontendService.Engine.Placement;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

[TestClass]
public class ClusterBuilderTests
{
    private static ClusterBuilder CreateBuilder() =>
        new(new IReplicaPlacementStrategy[]
        {
            new MaxAZSpreadPlacementStrategy(),
            new PackByColoPlacementStrategy(),
            new RandomPlacementStrategy(new System.Random(1)),
        });

    private static ClusterSpec BaseSpec() => new()
    {
        Name = "T1",
        DefaultStrategy = PlacementStrategy.MaxAZSpread,
        NodeGroups = new()
        {
            new NodeGroupSpec { AZ = "AZ1", Colo = "C1", Row = "R1", Count = 2 },
            new NodeGroupSpec { AZ = "AZ2", Colo = "C2", Row = "R1", Count = 2 },
            new NodeGroupSpec { AZ = "AZ3", Colo = "C3", Row = "R1", Count = 2 },
        },
        Applications = new()
        {
            new AppSpec { ServiceName = "ServiceA", PartitionCount = 2, TargetReplicaSetSize = 3 },
        },
    };

    [TestMethod]
    public void Build_GeneratesExpectedNodesAndPartitions()
    {
        var cluster = CreateBuilder().Build(BaseSpec());

        Assert.AreEqual(6, cluster.Nodes.Count);
        Assert.AreEqual(2, cluster.Partitions.Count);
        Assert.IsTrue(cluster.Partitions.All(p => p.Replicas.Count == 3));
        Assert.IsTrue(cluster.Partitions.All(p => p.Replicas.Count(r => r.IsPrimary) == 1));
    }

    [TestMethod]
    public void Build_GeneratedNodeNamesAreUnique()
    {
        var cluster = CreateBuilder().Build(BaseSpec());
        Assert.AreEqual(cluster.Nodes.Count, cluster.Nodes.Select(n => n.Name).Distinct().Count());
    }

    [TestMethod]
    public void Build_ReplicasReferenceClusterNodeInstances()
    {
        var cluster = CreateBuilder().Build(BaseSpec());
        foreach (var replica in cluster.Partitions.SelectMany(p => p.Replicas))
        {
            Assert.IsTrue(cluster.Nodes.Contains(replica.Node),
                "Replica.Node must be one of the cluster's node instances (reference sharing)");
        }
    }

    [TestMethod]
    public void Build_ManualPlacement_PlacesOnSpecifiedNodes()
    {
        var spec = BaseSpec();
        // Discover generated node names first (prefix = AZ-Colo-Row-NN).
        var probe = CreateBuilder().Build(spec);
        var firstThree = probe.Nodes.Take(3).Select(n => n.Name).ToList();

        spec.Applications = new()
        {
            new AppSpec
            {
                ServiceName = "Svc",
                PartitionCount = 1,
                TargetReplicaSetSize = 3,
                Strategy = PlacementStrategy.Manual,
                ManualPlacements = new()
                {
                    new ManualPlacement { PartitionId = "Svc-P01", NodeNames = firstThree },
                },
            },
        };

        var cluster = CreateBuilder().Build(spec);
        var partition = cluster.Partitions.Single();
        CollectionAssert.AreEqual(firstThree, partition.Replicas.Select(r => r.Node.Name).ToList());
        Assert.IsTrue(partition.Replicas[0].IsPrimary, "First manual node is the primary");
    }

    [TestMethod]
    public void Build_ExplicitNode_OverridesGeneratedPlacement()
    {
        var spec = BaseSpec();
        var probe = CreateBuilder().Build(spec);
        var firstName = probe.Nodes.First().Name;

        spec.ExplicitNodes = new()
        {
            new Node { Name = firstName, AZ = "AZ-X", Colo = "C-X", Row = "R-X" },
        };

        var cluster = CreateBuilder().Build(spec);
        var overridden = cluster.Nodes.Single(n => n.Name == firstName);
        Assert.AreEqual("AZ-X", overridden.AZ);
        Assert.AreEqual(6, cluster.Nodes.Count, "Overriding an existing name must not add a node");
    }
}
