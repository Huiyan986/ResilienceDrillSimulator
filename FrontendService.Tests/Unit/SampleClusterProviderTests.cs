// FrontendService.Tests/Unit/SampleClusterProviderTests.cs
using System.Linq;
using FrontendService.Data;

namespace FrontendService.Tests.Unit;

[TestClass]
public class SampleClusterProviderTests
{
    [TestMethod]
    public void GetCluster_HasExpectedTopology()
    {
        var cluster = new SampleClusterProvider().GetCluster();

        Assert.AreEqual(12, cluster.Nodes.Count);
        Assert.AreEqual(8, cluster.Partitions.Count);
        Assert.IsTrue(cluster.Partitions.All(p => p.Replicas.Count(r => r.IsPrimary) == 1),
            "Every partition should have exactly one primary");
    }

    [TestMethod]
    public void GetCluster_ReturnsFreshCloneEachCall()
    {
        var provider = new SampleClusterProvider();

        var first = provider.GetCluster();
        first.Nodes[0].IsLost = true; // mutate the first copy

        var second = provider.GetCluster();
        Assert.IsFalse(second.Nodes[0].IsLost, "Second call must be an independent healthy clone");
    }

    [TestMethod]
    public void GetCluster_ReplicasReferenceNodesInSameInstance()
    {
        var cluster = new SampleClusterProvider().GetCluster();

        foreach (var replica in cluster.Partitions.SelectMany(p => p.Replicas))
            Assert.IsTrue(cluster.Nodes.Contains(replica.Node),
                "Replica.Node must point at a node within the same cluster instance");
    }
}