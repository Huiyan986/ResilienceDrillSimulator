using System.Threading;
using System.Threading.Tasks;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Services
{
    /// <summary>
    /// Service for orchestrating resilience drill simulations
    /// </summary>
    public interface ISimulationService
    {
        /// <summary>
        /// Runs a simulation and returns the report
        /// </summary>
        /// <param name="request">Failure scenario to simulate</param>
        /// <param name="includeResilienceAnalysis">Run the AZ/Colo/Row resilience sweep</param>
        /// <param name="includeAiAnalysis">Attach the drill insight (blast radius, partition risk, layout findings, analyst narrative)</param>
        Task<DrillReport> RunSimulationAsync(
            FailureRequest request,
            bool includeResilienceAnalysis = false,
            bool includeAiAnalysis = false);

        /// <summary>
        /// Gets a cached simulation result by ID
        /// </summary>
        Task<ReadinessResult?> GetSimulationResultAsync(string simulationId);

        /// <summary>
        /// Gets a cached drill report by ID
        /// </summary>
        Task<DrillReport?> GetReportAsync(string reportId);

        /// <summary>
        /// Recomputes the drill insight for an existing report against the currently
        /// active topology, persists it on the report and returns it.
        /// Returns null when the report does not exist.
        /// </summary>
        Task<DrillInsight?> AnalyzeReportAsync(string reportId, CancellationToken cancellationToken = default);
    }
}
