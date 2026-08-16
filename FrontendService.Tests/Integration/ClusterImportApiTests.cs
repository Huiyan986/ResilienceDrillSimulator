// FrontendService.Tests/Integration/ClusterImportApiTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Integration;

[TestClass]
public class ClusterImportApiTests
{
    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    private const string Manifest = """
<?xml version="1.0" encoding="utf-8"?>
<ClusterManifest xmlns="http://schemas.microsoft.com/2011/01/fabric" Name="WARP-Test" Version="1.0">
  <Infrastructure>
    <WindowsServer>
      <NodeList>
        <Node NodeName="N1" NodeTypeRef="nt1" FaultDomain="fd:/AZ1/C1/R1" UpgradeDomain="UD0" />
        <Node NodeName="N2" NodeTypeRef="nt1" FaultDomain="fd:/AZ2/C2/R1" UpgradeDomain="UD1" />
        <Node NodeName="N3" NodeTypeRef="nt1" FaultDomain="fd:/AZ3/C3/R1" UpgradeDomain="UD2" />
      </NodeList>
    </WindowsServer>
  </Infrastructure>
</ClusterManifest>
""";

    [TestMethod]
    public async Task ImportPreview_ParsesManifest_ReturnsTopologyWithoutPersisting()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/cluster/import/preview",
            new { manifestXml = Manifest, name = "preview-only" });
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        var cluster = await resp.Content.ReadFromJsonAsync<Cluster>(Json);
        Assert.AreEqual(3, cluster!.Nodes.Count);
        Assert.IsTrue(cluster.Partitions.Count > 0);

        var list = await _fx.Client.GetFromJsonAsync<string[]>("/api/v1/cluster/topologies", Json);
        Assert.IsFalse(System.Array.Exists(list!, n => n == "preview-only"));
    }

    [TestMethod]
    public async Task Import_SavesNamedTopology_FromManifest()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/cluster/import",
            new { manifestXml = Manifest, name = "WARP-Test" });
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        var list = await _fx.Client.GetFromJsonAsync<string[]>("/api/v1/cluster/topologies", Json);
        CollectionAssert.Contains(list, "WARP-Test");

        // Activate it and confirm the active cluster reflects the imported nodes.
        var activate = await _fx.Client.PutAsync("/api/v1/cluster/active/WARP-Test", null);
        Assert.AreEqual(HttpStatusCode.NoContent, activate.StatusCode);

        var active = await _fx.Client.GetFromJsonAsync<Cluster>("/api/v1/cluster", Json);
        Assert.AreEqual(3, active!.Nodes.Count);
    }

    [TestMethod]
    public async Task ImportPreview_InvalidXml_Returns400()
    {
        var resp = await _fx.Client.PostAsJsonAsync("/api/v1/cluster/import/preview",
            new { manifestXml = "<not-valid", name = "x" });
        Assert.AreEqual(HttpStatusCode.BadRequest, resp.StatusCode);
    }
}
