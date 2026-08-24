using System;
using System.Threading;
using System.Threading.Tasks;
using FrontendService.Engine;
using FrontendService.Engine.Analysis;
using FrontendService.Services.Ai;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;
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
        private readonly DrillInsightBuilder _insightBuilder;
        private readonly IDrillAnalyst _analyst;

        public SimulationService(
            IClusterStore clusterStore,
            IReportStore reportStore,
            FailureInjectionEngine injectionEngine,
            ReadinessCalculator readinessCalculator,
            ResilienceScopeAnalyzer scopeAnalyzer,
            DrillReportGenerator reportGenerator,
            ISimulationCache cache,
            DrillInsightBuilder insightBuilder,
            IDrillAnalyst analyst)
        {
            _clusterStore = clusterStore;
            _reportStore = reportStore;
            _injectionEngine = injectionEngine;
            _readinessCalculator = readinessCalculator;
            _scopeAnalyzer = scopeAnalyzer;
            _reportGenerator = reportGenerator;
            _cache = cache;
            _insightBuilder = insightBuilder;
            _analyst = analyst;
        }

        /// <summary>
        /// Runs a complete simulation: baseline readiness -> inject failure -> calculate after readiness -> generate report
        /// </summary>
        public async Task<DrillReport> RunSimulationAsync(
            FailureRequest request,
            bool includeResilienceAnalysis = false,
            bool includeAiAnalysis = false)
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

            // Optional: deterministic blast-radius / risk / layout analysis plus the
            // analyst narrative. `cluster` already carries the injected failure.
            if (includeAiAnalysis)
            {
                report.Insight = await BuildInsightAsync(report, cluster);
            }

            // Persist the report durably and cache the readiness result (30 min TTL)
            await _reportStore.SaveReportAsync(report);
            await _cache.SetAsync($"result:{report.Id}", afterReadiness, TimeSpan.FromMinutes(30));

            return report;
        }

        /// <summary>
        /// Recomputes the insight for an existing report against the active topology
        /// and persists it back onto the report.
        /// </summary>
        public async Task<DrillInsight?> AnalyzeReportAsync(string reportId, CancellationToken cancellationToken = default)
        {
            var report = await _reportStore.GetReportAsync(reportId);
            if (report == null)
            {
                return null;
            }

            // Replay the report's failure against the current active topology so the
            // post-failure state the analyzers see matches the drill exactly.
            var cluster = await _clusterStore.GetClusterAsync();
            if (report.FailureScenario != null)
            {
                _injectionEngine.InjectFailure(cluster, report.FailureScenario);
            }

            report.Insight = await BuildInsightAsync(report, cluster, cancellationToken);
            await _reportStore.SaveReportAsync(report);

            return report.Insight;
        }

        /// <summary>
        /// Builds the deterministic facts, then asks the analyst for the narrative.
        /// </summary>
        private async Task<DrillInsight> BuildInsightAsync(
            DrillReport report,
            Cluster postFailureCluster,
            CancellationToken cancellationToken = default)
        {
            // CloneCluster resets IsLost, which gives us the healthy baseline the
            // blast-radius and layout analyzers must reason about.
            var baseline = SampleClusterFactory.CloneCluster(postFailureCluster);

            var insight = _insightBuilder.BuildFacts(report.Id, baseline, postFailureCluster);
            insight.Analysis = await _analyst.AnalyzeAsync(new DrillAnalysisContext(report, insight), cancellationToken);

            return insight;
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
