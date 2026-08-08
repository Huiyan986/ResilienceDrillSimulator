// FrontendService.Tests/Integration/HealthAndClusterApiTests.cs
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Integration;

[TestClass]
public class HealthAndClusterApiTests
{
    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    [TestMethod]
    public async Task Health_Returns200_AndHealthyStatus()
    {
        var resp = await _fx.Client.GetAsync("/health");
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        Assert.IsTrue(doc.RootElement.GetProperty("success").GetBoolean());
        Assert.AreEqual("Healthy", doc.RootElement.GetProperty("data").GetProperty("status").GetString());
    }

    [TestMethod]
    public async Task ApiHealth_Returns200_AndHealthyStatusWithUptime()
    {
        var resp = await _fx.Client.GetAsync("/api/v1/health");
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        Assert.AreEqual("Healthy", doc.RootElement.GetProperty("status").GetString());
        Assert.IsTrue(doc.RootElement.TryGetProperty("uptime", out _));
        Assert.IsTrue(doc.RootElement.TryGetProperty("timestamp", out _));
    }

    [TestMethod]
    public async Task Cluster_Returns200_AndTopology()
    {
        var resp = await _fx.Client.GetAsync("/api/v1/cluster");
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        var cluster = JsonSerializer.Deserialize<Cluster>(await resp.Content.ReadAsStringAsync(), Json)!;
        Assert.AreEqual(12, cluster.Nodes.Count);
        Assert.AreEqual(8, cluster.Partitions.Count);
    }
}