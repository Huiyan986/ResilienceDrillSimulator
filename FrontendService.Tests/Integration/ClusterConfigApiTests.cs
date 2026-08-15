// FrontendService.Tests/Integration/ClusterConfigApiTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Integration;

[TestClass]
public class ClusterConfigApiTests
{
    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    private static object ValidSpec(string name) => new
    {
        name,
        nodeGroups = new[]
        {
            new { az = "AZ1", colo = "C1", row = "R1", count = 2 },
            new { az = "AZ2", colo = "C2", row = "R1", count = 2 },
            new { az = "AZ3", colo = "C3", row = "R1", count = 2 },
        },
        applications = new[]
        {
            new { serviceName = "Svc", partitionCount = 2, targetReplicaSetSize = 3 },
        },
        defaultStrategy = 0, // MaxAZSpread
    };

    [TestMethod]
    public async Task Build_ValidSpec_ReturnsTopologyWithoutPersisting()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/cluster/build", ValidSpec("preview"));
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        var cluster = await resp.Content.ReadFromJsonAsync<Cluster>(Json)!;
        Assert.AreEqual(6, cluster!.Nodes.Count);
        Assert.AreEqual(2, cluster.Partitions.Count);

        // Not persisted as a named topology.
        var list = await _fx.Client.GetFromJsonAsync<string[]>("/api/v1/cluster/topologies", Json);
        Assert.IsFalse(System.Array.Exists(list!, n => n == "preview"));
    }

    [TestMethod]
    public async Task Build_InvalidSpec_Returns400()
    {
        var bad = new { name = "", nodeGroups = System.Array.Empty<object>(), applications = System.Array.Empty<object>(), defaultStrategy = 0 };
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/cluster/build", bad);
        Assert.AreEqual(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [TestMethod]
    public async Task SaveListActivate_RoundTrip()
    {
        var save = await _fx.Client.PostAsJsonAsync("/api/v1/cluster/topologies", ValidSpec("prod"));
        Assert.AreEqual(HttpStatusCode.OK, save.StatusCode);

        var list = await _fx.Client.GetFromJsonAsync<string[]>("/api/v1/cluster/topologies", Json);
        CollectionAssert.Contains(list, "prod");

        var activate = await _fx.Client.PutAsync("/api/v1/cluster/active/prod", null);
        Assert.AreEqual(HttpStatusCode.NoContent, activate.StatusCode);

        // Active cluster now reflects the saved 6-node topology.
        var active = await _fx.Client.GetFromJsonAsync<Cluster>("/api/v1/cluster", Json);
        Assert.AreEqual(6, active!.Nodes.Count);
    }

    [TestMethod]
    public async Task Activate_UnknownName_Returns404()
    {
        var resp = await _fx.Client.PutAsync("/api/v1/cluster/active/does-not-exist", null);
        Assert.AreEqual(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [TestMethod]
    public async Task Delete_RemovesTopology()
    {
        await _fx.Client.PostAsJsonAsync("/api/v1/cluster/topologies", ValidSpec("temp"));
        var del = await _fx.Client.DeleteAsync("/api/v1/cluster/topologies/temp");
        Assert.AreEqual(HttpStatusCode.NoContent, del.StatusCode);

        var get = await _fx.Client.GetAsync("/api/v1/cluster/topologies/temp");
        Assert.AreEqual(HttpStatusCode.NotFound, get.StatusCode);
    }
}
