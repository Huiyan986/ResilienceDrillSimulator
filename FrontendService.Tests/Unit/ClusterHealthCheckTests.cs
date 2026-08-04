// FrontendService.Tests/Unit/ClusterHealthCheckTests.cs
using System.Threading.Tasks;
using FrontendService.Data;
using FrontendService.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FrontendService.Tests.Unit;

[TestClass]
public class ClusterHealthCheckTests
{
    [TestMethod]
    public async Task CheckHealthAsync_WithPopulatedCluster_ReturnsHealthy()
    {
        var sut = new ClusterHealthCheck(new SampleClusterProvider());

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        Assert.AreEqual(HealthStatus.Healthy, result.Status);
    }

    [TestMethod]
    public async Task CheckHealthAsync_Healthy_DescriptionReportsNodeCount()
    {
        var sut = new ClusterHealthCheck(new SampleClusterProvider());

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        // SampleClusterProvider always builds a 12-node cluster.
        StringAssert.Contains(result.Description, "12 nodes");
    }
}
