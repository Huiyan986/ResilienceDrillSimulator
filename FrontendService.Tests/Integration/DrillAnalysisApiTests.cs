// FrontendService.Tests/Integration/DrillAnalysisApiTests.cs
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Tests.Integration;

[TestClass]
public class DrillAnalysisApiTests
{
    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    private static async Task<DrillReport> RunDrillAsync(FailureRequest request, bool includeAiAnalysis = false)
    {
        var query = includeAiAnalysis ? "?includeAiAnalysis=true" : string.Empty;
        var resp = await _fx.Client.PostAsJsonAsync($"/api/v1/simulation/run{query}", request);
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<DrillReport>(Json))!;
    }

    [TestMethod]
    public async Task RunSimulation_WithoutFlag_DoesNotComputeInsight()
    {
        var report = await RunDrillAsync(new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" });

        Assert.IsNull(report.Insight, "Analysis is opt-in so a plain drill stays cheap");
    }

    [TestMethod]
    public async Task RunSimulation_WithFlag_ReturnsFullInsight()
    {
        var report = await RunDrillAsync(
            new FailureRequest { FailureType = FailureType.Colo, Failure = "Colo-East" },
            includeAiAnalysis: true);

        Assert.IsNotNull(report.Insight);
        var insight = report.Insight!;
        Assert.AreEqual(report.Id, insight.ReportId);
        Assert.IsTrue(insight.DomainImpacts.Count > 0);
        Assert.IsTrue(insight.PartitionRisks.Count > 0);
        Assert.IsTrue(insight.Findings.Count > 0);
        Assert.IsFalse(string.IsNullOrWhiteSpace(insight.Analysis.Summary));
        Assert.IsTrue(insight.Analysis.RecoverySteps.Count > 0);
        Assert.IsTrue(insight.Analysis.Optimizations.Count > 0);
        Assert.IsTrue(insight.Analysis.IsFallback, "No LLM analyst is configured in tests");
    }

    [TestMethod]
    public async Task GetAnalysis_BeforeAnalyzing_Returns404()
    {
        var report = await RunDrillAsync(new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ2" });

        var resp = await _fx.Client.GetAsync($"/api/v1/reports/{report.Id}/analysis");

        Assert.AreEqual(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [TestMethod]
    public async Task PostAnalysis_ThenGet_RoundTrips()
    {
        var report = await RunDrillAsync(new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" });

        var post = await _fx.Client.PostAsync($"/api/v1/reports/{report.Id}/analysis", content: null);
        Assert.AreEqual(HttpStatusCode.OK, post.StatusCode);
        var created = (await post.Content.ReadFromJsonAsync<DrillInsight>(Json))!;
        Assert.AreEqual(report.Id, created.ReportId);
        Assert.IsTrue(created.PartitionRisks.Count > 0);

        var get = await _fx.Client.GetAsync($"/api/v1/reports/{report.Id}/analysis");
        Assert.AreEqual(HttpStatusCode.OK, get.StatusCode);
        var fetched = (await get.Content.ReadFromJsonAsync<DrillInsight>(Json))!;
        Assert.AreEqual(created.ReportId, fetched.ReportId);
        Assert.AreEqual(created.LayoutScore, fetched.LayoutScore);
    }

    [TestMethod]
    public async Task PostAnalysis_UnknownReport_Returns404()
    {
        var resp = await _fx.Client.PostAsync($"/api/v1/reports/{System.Guid.NewGuid()}/analysis", content: null);

        Assert.AreEqual(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [TestMethod]
    public async Task Analysis_RanksTheMostDamagingDomainFirst()
    {
        var report = await RunDrillAsync(
            new FailureRequest { FailureType = FailureType.AZ, Failure = "AZ1" },
            includeAiAnalysis: true);

        var worst = report.Insight!.DomainImpacts[0];

        Assert.AreEqual("Colo-East", worst.Value);
        Assert.IsTrue(worst.IsSinglePointOfFailure);
        Assert.AreEqual(0.0, worst.ReadinessAfterPercent, 0.001);
    }
}
