// FrontendService.Tests/Integration/RealClusterImportApiTests.cs
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Integration;

/// <summary>
/// Exercises the real-cluster catalog and import endpoints end to end against the
/// offline Kusto fixtures, which is the default configuration.
/// </summary>
[TestClass]
public class RealClusterImportApiTests
{
    private const string FixtureCluster = "AsgardCore-Prod-asiaeast-0-058";

    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    private sealed class ImportStats
    {
        public int TotalPartitions { get; set; }
        public int TotalNodes { get; set; }
        public int TotalReplicas { get; set; }
        public int ExcludedPartitions { get; set; }
        public int NotReadyReplicas { get; set; }
        public int DistinctAZs { get; set; }
        public int DistinctColos { get; set; }
    }

    private sealed class ImportResponse
    {
        public string TopologyName { get; set; } = string.Empty;
        public bool Persisted { get; set; }
        public bool Activated { get; set; }
        public Cluster Cluster { get; set; } = new();
        public ClusterSummary? Summary { get; set; }
        public ImportStats Stats { get; set; } = new();
    }

    [TestMethod]
    public async Task GetCatalog_ReturnsImportableClusters()
    {
        var catalog = await _fx.Client.GetFromJsonAsync<ClusterSummary[]>("/api/v1/realclusters", Json);

        Assert.IsNotNull(catalog);
        Assert.IsTrue(catalog!.Length > 0, "Catalog should list clusters from the fixture.");
        Assert.IsTrue(
            catalog.Any(c => c.ClusterName == FixtureCluster),
            "Fixture cluster should be present in the catalog.");
        Assert.IsTrue(
            catalog.All(c => c.TotalPartitions > 0),
            "Clusters with no partitions must be filtered out.");
    }

    [TestMethod]
    public async Task GetCatalog_SearchNarrowsResults()
    {
        var filtered = await _fx.Client.GetFromJsonAsync<ClusterSummary[]>(
            "/api/v1/realclusters?search=asiaeast", Json);

        Assert.IsNotNull(filtered);
        Assert.IsTrue(filtered!.Length > 0);
        Assert.IsTrue(filtered.All(c => c.ClusterName.Contains("asiaeast")));
    }

    [TestMethod]
    public async Task GetCatalog_ExposesNullableResilienceExpectations()
    {
        var catalog = await _fx.Client.GetFromJsonAsync<ClusterSummary[]>("/api/v1/realclusters", Json);

        // The upstream data leaves the expectation unset for some clusters, which
        // must survive as null rather than collapsing to false.
        Assert.IsTrue(
            catalog!.Any(c => c.ExpectedColoResilience is null),
            "At least one catalog entry should have an unset colo expectation.");
    }

    [TestMethod]
    public async Task Import_Preview_DoesNotPersistTopology()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/realclusters/import",
            new { clusterName = FixtureCluster, name = "preview-real", preview = true });

        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<ImportResponse>(Json);

        Assert.IsFalse(body!.Persisted);
        Assert.AreEqual(500, body.Stats.TotalPartitions);
        Assert.AreEqual(102, body.Stats.TotalNodes);

        var topologies = await _fx.Client.GetFromJsonAsync<string[]>("/api/v1/cluster/topologies", Json);
        Assert.IsFalse(topologies!.Contains("preview-real"));
    }

    [TestMethod]
    public async Task Import_PersistsTopologyAndReportsBaselineDamage()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/realclusters/import",
            new { clusterName = FixtureCluster, name = "imported-real" });

        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<ImportResponse>(Json);

        Assert.IsTrue(body!.Persisted);
        Assert.AreEqual("imported-real", body.TopologyName);
        Assert.AreEqual(2592, body.Stats.TotalReplicas);

        // Baseline production damage is reported separately rather than being
        // attributed to a drill.
        Assert.AreEqual(24, body.Stats.ExcludedPartitions);
        Assert.AreEqual(120, body.Stats.NotReadyReplicas);

        // Catalog metadata rides along so the UI can flag out-of-scope drills.
        Assert.IsNotNull(body.Summary);
        Assert.AreEqual(1, body.Stats.DistinctAZs);

        var topologies = await _fx.Client.GetFromJsonAsync<string[]>("/api/v1/cluster/topologies", Json);
        Assert.IsTrue(topologies!.Contains("imported-real"));
    }

    [TestMethod]
    public async Task GetCatalog_MarksOnlyClustersWithAFixtureAsImportable()
    {
        var catalog = await _fx.Client.GetFromJsonAsync<ClusterSummary[]>("/api/v1/realclusters", Json);

        // Offline mode can only serve clusters that have a partitions-*.json
        // fixture, so the catalog must flag the rest as unimportable rather than
        // letting the UI offer an import that is guaranteed to 404.
        var importable = catalog!.Where(c => c.SnapshotAvailable).ToList();

        Assert.IsTrue(
            importable.Any(c => c.ClusterName == FixtureCluster),
            "The cluster with a fixture must be marked importable.");
        Assert.IsTrue(
            catalog.Any(c => !c.SnapshotAvailable),
            "Clusters without a fixture must be marked unimportable.");
    }

    [TestMethod]
    public async Task Import_UnknownCluster_Returns404()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/realclusters/import",
            new { clusterName = "No-Such-Cluster-999" });

        Assert.AreEqual(HttpStatusCode.NotFound, resp.StatusCode);

        // The message must explain how to resolve it, not just state the absence.
        var body = await resp.Content.ReadAsStringAsync();
        Assert.IsTrue(
            body.Contains("partitions-") && body.Contains("UseKusto"),
            $"404 body should explain how to make the cluster importable. Actual: {body}");
    }

    [TestMethod]
    public async Task Import_MissingClusterName_Returns400()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/realclusters/import",
            new { clusterName = "" });

        Assert.AreEqual(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [TestMethod]
    public async Task ImportedTopology_CanBeActivatedAndDrilled()
    {
        var importResp = await _fx.Client.PostAsJsonAsync("/api/v1/realclusters/import",
            new { clusterName = FixtureCluster, name = "drillable-real", activate = true });
        Assert.AreEqual(HttpStatusCode.OK, importResp.StatusCode);

        var body = await importResp.Content.ReadFromJsonAsync<ImportResponse>(Json);
        Assert.IsTrue(body!.Activated);

        // Run a colo drill against the imported production topology.
        var colo = body.Cluster.Nodes.First().Colo;
        var drillResp = await _fx.Client.PostAsJsonAsync("/api/v1/simulation/run",
            new FailureRequest { FailureType = FailureType.Colo, Failure = colo });

        Assert.AreEqual(HttpStatusCode.OK, drillResp.StatusCode);

        var report = await drillResp.Content.ReadFromJsonAsync<DrillReport>(Json);
        Assert.IsNotNull(report);

        // The imported cluster is healthy at baseline once pre-existing production
        // damage is excluded, so the drill measures only the injected failure.
        Assert.AreEqual(100.0, report!.BeforeReadinessPercent, 0.001);
        Assert.IsTrue(
            report.AfterReadinessPercent <= 100.0,
            "Readiness after injecting a colo failure must not exceed baseline.");
    }
}
