using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using FrontendService.Services;
using ResilienceDrill.Models;
using ResilienceDrill.Models.Analysis;

namespace FrontendService.Controllers
{
    /// <summary>
    /// Drill report retrieval endpoint
    /// </summary>
    [Route("api/v1/[controller]")]
    [ApiController]
    public class ReportsController : ControllerBase
    {
        private readonly ISimulationService _simulationService;

        public ReportsController(ISimulationService simulationService)
        {
            _simulationService = simulationService;
        }

        /// <summary>
        /// GET /api/v1/reports/{reportId}
        /// Retrieves a cached drill report by ID
        /// </summary>
        [HttpGet("{reportId}")]
        public async Task<ActionResult<DrillReport>> GetReport(string reportId)
        {
            var report = await _simulationService.GetReportAsync(reportId);

            if (report == null)
            {
                return NotFound(new { error = $"Report '{reportId}' not found or expired" });
            }

            return Ok(report);
        }

        /// <summary>
        /// GET /api/v1/reports/{reportId}/analysis
        /// Returns the drill insight previously computed for this report.
        /// </summary>
        [HttpGet("{reportId}/analysis")]
        public async Task<ActionResult<DrillInsight>> GetAnalysis(string reportId)
        {
            var report = await _simulationService.GetReportAsync(reportId);

            if (report == null)
            {
                return NotFound(new { error = $"Report '{reportId}' not found or expired" });
            }

            if (report.Insight == null)
            {
                return NotFound(new { error = $"Report '{reportId}' has not been analyzed yet. POST to this URL to generate the analysis." });
            }

            return Ok(report.Insight);
        }

        /// <summary>
        /// POST /api/v1/reports/{reportId}/analysis
        /// Computes (or recomputes) the drill insight for this report against the
        /// currently active topology and stores it on the report.
        /// </summary>
        [HttpPost("{reportId}/analysis")]
        public async Task<ActionResult<DrillInsight>> CreateAnalysis(string reportId, CancellationToken cancellationToken)
        {
            var insight = await _simulationService.AnalyzeReportAsync(reportId, cancellationToken);

            if (insight == null)
            {
                return NotFound(new { error = $"Report '{reportId}' not found or expired" });
            }

            return Ok(insight);
        }
    }
}
