using System;
using System.Threading;
using System.Threading.Tasks;
using FrontendService.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FrontendService.HealthChecks
{
    /// <summary>
    /// Readiness check that verifies the cluster topology data can be loaded.
    /// </summary>
    public sealed class ClusterHealthCheck : IHealthCheck
    {
        private readonly SampleClusterProvider _clusterProvider;

        public ClusterHealthCheck(SampleClusterProvider clusterProvider)
        {
            _clusterProvider = clusterProvider;
        }

        public Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var cluster = _clusterProvider.GetCluster();
                if (cluster != null && cluster.Nodes.Count > 0)
                {
                    return Task.FromResult(HealthCheckResult.Healthy(
                        $"Cluster '{cluster.ClusterId}' has {cluster.Nodes.Count} nodes"));
                }

                return Task.FromResult(HealthCheckResult.Unhealthy(
                    "Cluster data is empty or unavailable"));
            }
            catch (Exception ex)
            {
                return Task.FromResult(HealthCheckResult.Unhealthy(
                    "Failed to load cluster data", ex));
            }
        }
    }
}
