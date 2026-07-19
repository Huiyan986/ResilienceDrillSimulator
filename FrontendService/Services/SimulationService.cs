using System;
using System.Threading.Tasks;
using FrontendService.Data;
using FrontendService.Engine;
using ResilienceDrill.Models;

namespace FrontendService.Services
{
    /// <summary>
    /// Orchestrates simulation execution and caching
    /// </summary>
    public class SimulationService : ISimulationService
    {
        private readonly SampleClusterProvider _clusterProvider;
        private readonly FailureInjectionEngine _injectionEngine;
        private readonly ReadinessCalculator _readinessCalculator;
        private readonly ResilienceScopeAnalyzer _scopeAnalyzer;
        private readonly DrillReportGenerator _reportGenerator;
        private readonly ISimulationCache _cache;

        public SimulationService(
            SampleClusterProvider clusterProvider,
            FailureInjectionEngine injectionEngine,
            ReadinessCalculator readinessCalculator,
            ResilienceScopeAnalyzer scopeAnalyzer,
            DrillReportGenerator reportGenerator,
            ISimulationCache cache)
        {
            _clusterProvider = clusterProvider;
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
            // Get a fresh cluster
            var cluster = _clusterProvider.GetCluster();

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
                var baselineCluster = _clusterProvider.GetCluster();
                resilienceAnalysis = _scopeAnalyzer.AnalyzeResilience(baselineCluster);
            }

            // Generate the report
            var report = _reportGenerator.GenerateReport(
                request,
                beforeReadiness,
                afterReadiness,
                affectedResources,
                resilienceAnalysis);

            // Cache the report and readiness result
            await _cache.SetAsync($"report:{report.Id}", report, TimeSpan.FromMinutes(30));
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
        /// Retrieves a cached drill report by ID
        /// </summary>
        public async Task<DrillReport?> GetReportAsync(string reportId)
        {
            return await _cache.GetAsync<DrillReport>($"report:{reportId}");
        }
    }
}
