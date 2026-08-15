// FrontendService.Tests/Unit/PlacementStrategyTests.cs
using System.Collections.Generic;
using System.Linq;
using FrontendService.Engine.Placement;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

[TestClass]
public class PlacementStrategyTests
{
    private static List<Node> Nodes()
    {
        return new List<Node>
        {
            new() { Name = "n1", AZ = "AZ1", Colo = "C1", Row = "R1" },
            new() { Name = "n2", AZ = "AZ1", Colo = "C1", Row = "R2" },
            new() { Name = "n3", AZ = "AZ2", Colo = "C2", Row = "R1" },
            new() { Name = "n4", AZ = "AZ3", Colo = "C2", Row = "R2" },
        };
    }

    [TestMethod]
    public void MaxAZSpread_PicksDistinctAZsFirst()
    {
        var chosen = new MaxAZSpreadPlacementStrategy().SelectNodes(Nodes(), 3);

        Assert.AreEqual(3, chosen.Count);
        // First 3 replicas should land on 3 distinct AZs (one per AZ round-robin).
        var azs = chosen.Select(n => n.AZ).ToList();
        Assert.AreEqual(3, azs.Distinct().Count(), "MaxAZSpread should use distinct AZs first");
    }

    [TestMethod]
    public void PackByColo_FillsLargestColoFirst()
    {
        var chosen = new PackByColoPlacementStrategy().SelectNodes(Nodes(), 2);

        Assert.AreEqual(2, chosen.Count);
        // C1 and C2 both have 2 nodes; the strategy fills a single Colo first.
        Assert.AreEqual(1, chosen.Select(n => n.Colo).Distinct().Count(),
            "PackByColo should keep the 2 replicas within one Colo");
    }

    [TestMethod]
    public void Random_IsDeterministicWithSeededRandom()
    {
        var nodes = Nodes();
        var a = new RandomPlacementStrategy(new System.Random(42)).SelectNodes(nodes, 3);
        var b = new RandomPlacementStrategy(new System.Random(42)).SelectNodes(nodes, 3);

        CollectionAssert.AreEqual(a.Select(n => n.Name).ToList(), b.Select(n => n.Name).ToList());
    }

    [TestMethod]
    public void Strategy_DegradesWhenReplicaCountExceedsNodes()
    {
        var chosen = new MaxAZSpreadPlacementStrategy().SelectNodes(Nodes(), 10);
        Assert.AreEqual(4, chosen.Count, "Should cap at available node count");
    }

    [TestMethod]
    public void Strategy_ReturnsEmptyForNoNodesOrZeroReplicas()
    {
        Assert.AreEqual(0, new MaxAZSpreadPlacementStrategy().SelectNodes(new List<Node>(), 3).Count);
        Assert.AreEqual(0, new PackByColoPlacementStrategy().SelectNodes(Nodes(), 0).Count);
    }
}
