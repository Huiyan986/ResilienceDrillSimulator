// FrontendService.Tests/Unit/NamedTopologyStoreTests.cs
using System.Threading.Tasks;
using FrontendService.Data;
using FrontendService.Services;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Unit;

[TestClass]
public class NamedTopologyStoreTests
{
    private static InMemoryClusterStore NewStore() => new(new SampleClusterProvider());

    private static Cluster SmallCluster(string id)
    {
        var c = new Cluster { ClusterId = id };
        c.Nodes.Add(new Node { Name = "N1", AZ = "AZ1", Colo = "C1", Row = "R1" });
        return c;
    }

    [TestMethod]
    public async Task SaveThenList_ReturnsSortedNames()
    {
        var store = NewStore();
        await store.SaveTopologyAsync("beta", SmallCluster("beta"));
        await store.SaveTopologyAsync("alpha", SmallCluster("alpha"));

        var names = await store.ListTopologyNamesAsync();
        CollectionAssert.AreEqual(new[] { "alpha", "beta" }, names.ToArray());
    }

    [TestMethod]
    public async Task GetTopology_ReturnsIndependentClone()
    {
        var store = NewStore();
        await store.SaveTopologyAsync("t", SmallCluster("t"));

        var first = await store.GetTopologyAsync("t");
        first!.Nodes[0].IsLost = true;
        var second = await store.GetTopologyAsync("t");

        Assert.IsFalse(second!.Nodes[0].IsLost, "Each read must be an independent clone");
    }

    [TestMethod]
    public async Task Delete_RemovesTopology()
    {
        var store = NewStore();
        await store.SaveTopologyAsync("t", SmallCluster("t"));
        await store.DeleteTopologyAsync("t");

        Assert.IsNull(await store.GetTopologyAsync("t"));
    }

    [TestMethod]
    public async Task SetActive_MakesTopologyTheActiveCluster()
    {
        var store = NewStore();
        await store.SaveTopologyAsync("custom", SmallCluster("custom-cluster"));

        await store.SetActiveTopologyAsync("custom");
        var active = await store.GetClusterAsync();

        Assert.AreEqual("custom-cluster", active.ClusterId);
        Assert.AreEqual(1, active.Nodes.Count);
    }

    [TestMethod]
    public async Task SetActive_UnknownName_Throws()
    {
        var store = NewStore();
        await Assert.ThrowsExactlyAsync<System.Collections.Generic.KeyNotFoundException>(
            () => store.SetActiveTopologyAsync("missing"));
    }
}
