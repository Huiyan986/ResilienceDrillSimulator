using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using FrontendService.Services;
using ResilienceDrill.Models;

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
    }
}
