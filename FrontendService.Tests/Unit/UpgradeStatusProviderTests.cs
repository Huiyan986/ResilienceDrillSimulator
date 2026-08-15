// FrontendService.Tests/Unit/UpgradeStatusProviderTests.cs
using System.Threading.Tasks;
using FrontendService.Services;

namespace FrontendService.Tests.Unit;

[TestClass]
public class UpgradeStatusProviderTests
{
    [TestMethod]
    public async Task GetUpgradeStatus_NeverThrows_ReturnsStatus()
    {
        // Whether or not a local SF cluster is reachable, the provider must return a
        // non-null status and never throw. When no cluster is reachable it degrades to
        // Available=false; when a cluster IS present it reports real progress.
        var provider = new UpgradeStatusProvider();

        var status = await provider.GetUpgradeStatusAsync();

        Assert.IsNotNull(status);
        // Lists are always initialized regardless of availability.
        Assert.IsNotNull(status.CompletedUpgradeDomains);
        Assert.IsNotNull(status.PendingUpgradeDomains);
    }
}
