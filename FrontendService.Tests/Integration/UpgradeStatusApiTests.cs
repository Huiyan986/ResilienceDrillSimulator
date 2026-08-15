// FrontendService.Tests/Integration/UpgradeStatusApiTests.cs
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ResilienceDrill.Models;

namespace FrontendService.Tests.Integration;

[TestClass]
public class UpgradeStatusApiTests
{
    private static ApiTestServerFixture _fx = null!;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [ClassInitialize] public static void Init(TestContext _) => _fx = new ApiTestServerFixture();
    [ClassCleanup] public static void Cleanup() => _fx.Dispose();

    [TestMethod]
    public async Task UpgradeStatus_Returns200_AndValidBody()
    {
        var resp = await _fx.Client.GetAsync("/api/v1/cluster/upgrade-status");
        Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode);

        var status = await resp.Content.ReadFromJsonAsync<UpgradeStatus>(Json);
        Assert.IsNotNull(status);
        // Available depends on whether a local SF cluster is reachable; either way the
        // endpoint must return a well-formed body with initialized UD lists.
        Assert.IsNotNull(status!.CompletedUpgradeDomains);
        Assert.IsNotNull(status.PendingUpgradeDomains);
    }
}
