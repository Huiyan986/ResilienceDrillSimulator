// FrontendService.Tests/Unit/SimulationCacheHealthCheckTests.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FrontendService;
using FrontendService.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FrontendService.Tests.Unit;

[TestClass]
public class SimulationCacheHealthCheckTests
{
    [TestMethod]
    public async Task CheckHealthAsync_WhenRoundTripSucceeds_ReturnsHealthy()
    {
        var cache = new FakeSimulationCache();
        var sut = new SimulationCacheHealthCheck(cache);

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        Assert.AreEqual(HealthStatus.Healthy, result.Status);
    }

    [TestMethod]
    public async Task CheckHealthAsync_RemovesProbeKey_LeavingCacheClean()
    {
        var cache = new FakeSimulationCache();
        var sut = new SimulationCacheHealthCheck(cache);

        await sut.CheckHealthAsync(new HealthCheckContext());

        Assert.AreEqual(0, cache.Store.Count, "Probe key must be removed after the check");
    }

    [TestMethod]
    public async Task CheckHealthAsync_WhenKeyMissingAfterSet_ReturnsUnhealthy()
    {
        // ExistsAsync always reports false -> round-trip is considered failed.
        var cache = new FakeSimulationCache { AlwaysReportMissing = true };
        var sut = new SimulationCacheHealthCheck(cache);

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        Assert.AreEqual(HealthStatus.Unhealthy, result.Status);
        Assert.AreEqual("Cache round-trip failed", result.Description);
    }

    [TestMethod]
    public async Task CheckHealthAsync_WhenCacheThrows_ReturnsUnhealthyWithException()
    {
        var boom = new InvalidOperationException("cache down");
        var cache = new FakeSimulationCache { SetException = boom };
        var sut = new SimulationCacheHealthCheck(cache);

        var result = await sut.CheckHealthAsync(new HealthCheckContext());

        Assert.AreEqual(HealthStatus.Unhealthy, result.Status);
        Assert.AreSame(boom, result.Exception);
    }

    /// <summary>
    /// Minimal in-memory <see cref="ISimulationCache"/> test double with hooks to
    /// simulate failure modes.
    /// </summary>
    private sealed class FakeSimulationCache : ISimulationCache
    {
        public Dictionary<string, object?> Store { get; } = new();

        /// <summary>When set, <see cref="SetAsync{T}"/> throws this exception.</summary>
        public Exception? SetException { get; set; }

        /// <summary>When true, <see cref="ExistsAsync"/> always returns false.</summary>
        public bool AlwaysReportMissing { get; set; }

        public Task<T?> GetAsync<T>(string key)
        {
            if (Store.TryGetValue(key, out var value) && value is T typed)
            {
                return Task.FromResult<T?>(typed);
            }

            return Task.FromResult<T?>(default);
        }

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null)
        {
            if (SetException is not null)
            {
                throw SetException;
            }

            Store[key] = value;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key)
        {
            Store.Remove(key);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key)
        {
            if (AlwaysReportMissing)
            {
                return Task.FromResult(false);
            }

            return Task.FromResult(Store.ContainsKey(key));
        }
    }
}
