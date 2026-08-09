using System;
using System.Threading.Tasks;
using FrontendService.Engine;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Stores;

namespace FrontendService.Services
{
    /// <summary>
    /// Orchestrates simulation execution and caching
    /// </summary>
    public class SimulationService : ISimulationService
    {
        private readonly IClusterStore _clusterStore;
        private readonly IReportStore _reportStore;
        private readonly FailureInjectionEngine _injectionEngine;
        private readonly ReadinessCalculator _readinessCalculator;
        private readonly ResilienceScopeAnalyzer _scopeAnalyzer;
        private readonly DrillReportGenerator _reportGenerator;
        private readonly ISimulationCache _cache;

        public SimulationService(
            IClusterStore clusterStore,
            IReportStore reportStore,
            FailureInjectionEngine injectionEngine,
            ReadinessCalculator readinessCalculator,
            ResilienceScopeAnalyzer scopeAnalyzer,
            DrillReportGenerator reportGenerator,
            ISimulationCache cache)
        {
            _clusterStore = clusterStore;
            _reportStore = reportStore;
            _injectionEngine = injectionEngine;
            _readinessCalculator = readinessCalculator;
            _scopeAnalyzer = scopeAnalyzer;
            _reportGenerator = reportGenerator;
            _cache = cache;
        }

        /// <summary>
        /// Runs a complete simulation: baseline readiness -> inject failure -> calculate after readiness -> generate report
        /// </summary>
        public async Task<DrillReport> RunSimulationAsync(FailureRequest request, bool includeResilienceAnalysis = false)
        {
            // Get a fresh cluster from the store
            var cluster = await _clusterStore.GetClusterAsync();

            // Calculate baseline readiness (before failure)
            var beforeReadiness = _readinessCalculator.CalculateReadiness(cluster);

            // Inject the failure
            var affectedResources = _injectionEngine.InjectFailure(cluster, request);

            // Calculate readiness after failure
            var afterReadiness = _readinessCalculator.CalculateReadiness(cluster);

            // Optional: analyze resilience scope (expensive - tests all AZ/Colo/Row)
            ResilienceScope? resilienceAnalysis = null;
            if (includeResilienceAnalysis)
            {
                var baselineCluster = await _clusterStore.GetClusterAsync();
                resilienceAnalysis = _scopeAnalyzer.AnalyzeResilience(baselineCluster);
            }

            // Generate the report
            var report = _reportGenerator.GenerateReport(
                request,
                beforeReadiness,
                afterReadiness,
                affectedResources,
                resilienceAnalysis);

            // Persist the report durably and cache the readiness result (30 min TTL)
            await _reportStore.SaveReportAsync(report);
            await _cache.SetAsync($"result:{report.Id}", afterReadiness, TimeSpan.FromMinutes(30));

            return report;
        }

        /// <summary>
        /// Retrieves a cached simulation result by ID
        /// </summary>
        public async Task<ReadinessResult?> GetSimulationResultAsync(string simulationId)
        {
            return await _cache.GetAsync<ReadinessResult>($"result:{simulationId}");
        }

        /// <summary>
        /// Retrieves a stored drill report by ID
        /// </summary>
        public async Task<DrillReport?> GetReportAsync(string reportId)
        {
            return await _reportStore.GetReportAsync(reportId);
        }
    }
}
