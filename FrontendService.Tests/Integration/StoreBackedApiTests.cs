// FrontendService.Tests/Integration/StoreBackedApiTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Integration;

/// <summary>
/// Verifies the API works through the IClusterStore / IReportStore abstractions
/// (the in-memory implementations are wired by default when UseStatefulStores is false).
/// </summary>
[TestClass]
public class StoreBackedApiTests
{
    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    [TestMethod]
    public async Task Cluster_IsServedFromClusterStore()
    {
        var resp = await _fx.Client.GetAsync("/api/v1/cluster");
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        var cluster = await resp.Content.ReadFromJsonAsync<Cluster>(Json)!;
        Assert.IsNotNull(cluster);
        Assert.AreEqual(12, cluster!.Nodes.Count);
        Assert.AreEqual(8, cluster.Partitions.Count);
    }

    [TestMethod]
    public async Task Report_PersistsInReportStore_AcrossSeparateRequests()
    {
        var run = await _fx.Client.PostAsJsonAsync("/api/v1/simulation/run",
            new FailureRequest { FailureType = FailureType.Colo, Failure = "Colo-West" });
        Assert.AreEqual(HttpStatusCode.OK, run.StatusCode);
        var report = await run.Content.ReadFromJsonAsync<DrillReport>(Json)!;

        // A brand-new request must still find the report from the durable store.
        var fetched = await _fx.Client.GetFromJsonAsync<DrillReport>($"/api/v1/reports/{report!.Id}", Json);
        Assert.IsNotNull(fetched);
        Assert.AreEqual(report.Id, fetched!.Id);
    }
}
