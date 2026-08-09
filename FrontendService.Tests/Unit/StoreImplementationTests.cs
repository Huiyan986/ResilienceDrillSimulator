// FrontendService.Tests/Unit/StoreImplementationTests.cs
using System.Threading.Tasks;
using FrontendService.Data;
using FrontendService.Services;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Tests.Unit;

/// <summary>
/// Exercises the IClusterStore / IReportStore contracts through the in-memory
/// implementations (the same contracts the stateful services implement over Remoting).
/// </summary>
[TestClass]
public class StoreImplementationTests
{
    [TestMethod]
    public async Task InMemoryClusterStore_GetCluster_ReturnsSeedTopology()
    {
        var store = new InMemoryClusterStore(new SampleClusterProvider());

        var cluster = await store.GetClusterAsync();

        Assert.AreEqual(12, cluster.Nodes.Count);
        Assert.AreEqual(8, cluster.Partitions.Count);
    }

    [TestMethod]
    public async Task InMemoryClusterStore_SaveThenGet_ReturnsSavedTopology()
    {
        var store = new InMemoryClusterStore(new SampleClusterProvider());
        var custom = new Cluster { ClusterId = "Custom-Cluster" };
        custom.Nodes.Add(new Node { Name = "N1", AZ = "AZ1", Colo = "C1", Row = "R1" });

        await store.SaveClusterAsync(custom);
        var loaded = await store.GetClusterAsync();

        Assert.AreEqual("Custom-Cluster", loaded.ClusterId);
        Assert.AreEqual(1, loaded.Nodes.Count);
    }

    [TestMethod]
    public async Task InMemoryClusterStore_GetCluster_ReturnsIndependentClone()
    {
        var store = new InMemoryClusterStore(new SampleClusterProvider());

        var first = await store.GetClusterAsync();
        first.Nodes[0].IsLost = true;
        var second = await store.GetClusterAsync();

        Assert.IsFalse(second.Nodes[0].IsLost, "Each read must be an independent healthy clone");
    }

    [TestMethod]
    public async Task InMemoryReportStore_SaveThenGet_RoundTrips()
    {
        var store = new InMemoryReportStore();
        var report = new DrillReport { Id = "report-1" };

        await store.SaveReportAsync(report);
        var loaded = await store.GetReportAsync("report-1");

        Assert.IsNotNull(loaded);
        Assert.AreEqual("report-1", loaded!.Id);
    }

    [TestMethod]
    public async Task InMemoryReportStore_GetMissing_ReturnsNull()
    {
        var store = new InMemoryReportStore();

        var loaded = await store.GetReportAsync("does-not-exist");

        Assert.IsNull(loaded);
    }

    [TestMethod]
    public async Task InMemoryReportStore_List_ReturnsAllSavedReports()
    {
        var store = new InMemoryReportStore();
        await store.SaveReportAsync(new DrillReport { Id = "a" });
        await store.SaveReportAsync(new DrillReport { Id = "b" });

        var all = await store.ListAsync();

        Assert.AreEqual(2, all.Count);
    }
}
