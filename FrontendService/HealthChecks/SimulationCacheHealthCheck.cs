using System;
using System.Threading;
using System.Threading.Tasks;
using FrontendService.Services;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FrontendService.HealthChecks
{
    /// <summary>
    /// Readiness check that performs a set/exists/remove round-trip against the
    /// simulation cache to verify it is reachable and writable.
    /// </summary>
    public sealed class SimulationCacheHealthCheck : IHealthCheck
    {
        private readonly ISimulationCache _cache;

        public SimulationCacheHealthCheck(ISimulationCache cache)
        {
            _cache = cache;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            var probeKey = $"__health_probe_{Guid.NewGuid():N}";
            try
            {
                await _cache.SetAsync(probeKey, "ok", TimeSpan.FromSeconds(5));
                var exists = await _cache.ExistsAsync(probeKey);

                return exists
                    ? HealthCheckResult.Healthy("Cache round-trip succeeded")
                    : HealthCheckResult.Unhealthy("Cache round-trip failed");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy("Cache probe threw an exception", ex);
            }
            finally
            {
                try
                {
                    await _cache.RemoveAsync(probeKey);
                }
                catch
                {
                    // Ignore cleanup failures; they must not affect the health result.
                }
            }
        }
    }
}
