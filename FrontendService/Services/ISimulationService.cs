using System.Threading.Tasks;
using ResilienceDrill.Models;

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
        Task<DrillReport> RunSimulationAsync(FailureRequest request, bool includeResilienceAnalysis = false);

        /// <summary>
        /// Gets a cached simulation result by ID
        /// </summary>
        Task<ReadinessResult?> GetSimulationResultAsync(string simulationId);

        /// <summary>
        /// Gets a cached drill report by ID
        /// </summary>
        Task<DrillReport?> GetReportAsync(string reportId);
    }
}
