// FrontendService.Tests/Integration/SimulationApiTests.cs
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Integration;

[TestClass]
public class SimulationApiTests
{
    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    [TestMethod]
    public async Task RunSimulation_AZ_ReturnsReportWithBaseline100()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/simulation/run",
            new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ2" });

        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);
        var report = await resp.Content.ReadFromJsonAsync<DrillReport>(Json)!;
        Assert.IsNotNull(report);
        Assert.IsFalse(string.IsNullOrWhiteSpace(report!.Id));
        Assert.AreEqual(100.0, report.BeforeReadinessPercent, 0.001);
    }

    [TestMethod]
    public async Task RunSimulation_NodesWithoutNodeNames_Returns400()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/simulation/run",
            new FailureRequest { FailureType = FailureType.Nodes, NodeNames = null });

        Assert.AreEqual(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [TestMethod]
    public async Task RunThenFetch_ReportAndResult_RoundTrip()
    {
        var run = await _fx.Client.PostAsJsonAsync("/api/v1/simulation/run",
            new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" });
        var report = await run.Content.ReadFromJsonAsync<DrillReport>(Json)!;
        var id = report!.Id;

        var reportResp = await _fx.Client.GetAsync($"/api/v1/reports/{id}");
        Assert.AreEqual(HttpStatusCode.OK, reportResp.StatusCode);
        var fetched = await reportResp.Content.ReadFromJsonAsync<DrillReport>(Json)!;
        Assert.AreEqual(id, fetched!.Id);

        var resultResp = await _fx.Client.GetAsync($"/api/v1/simulation/results/{id}");
        Assert.AreEqual(HttpStatusCode.OK, resultResp.StatusCode);
        var readiness = await resultResp.Content.ReadFromJsonAsync<ReadinessResult>(Json)!;
        Assert.IsNotNull(readiness);
    }

    [TestMethod]
    public async Task GetReport_UnknownId_Returns404()
    {
        // Under TestServer there is no wwwroot/index.html, so the SPA fallback cannot
        // mask the 404 — the NotFound is preserved.
        var resp = await _fx.Client.GetAsync($"/api/v1/reports/{System.Guid.NewGuid()}");
        Assert.AreEqual(HttpStatusCode.NotFound, resp.StatusCode);
    }
}