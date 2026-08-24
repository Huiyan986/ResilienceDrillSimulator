using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using FrontendService.Services;
using ResilienceDrill.Models;

namespace FrontendService.Controllers
{
    /// <summary>
    /// Simulation execution and results endpoints
    /// </summary>
    [Route("api/v1/[controller]")]
    [ApiController]
    public class SimulationController : ControllerBase
    {
        private readonly ISimulationService _simulationService;

        public SimulationController(ISimulationService simulationService)
        {
            _simulationService = simulationService;
        }

        /// <summary>
        /// POST /api/v1/simulation/run
        /// Runs a failure simulation and returns the report with ID
        /// </summary>
        /// <param name="request">Failure scenario to simulate</param>
        /// <param name="includeResilienceAnalysis">Optional: run full AZ/Colo/Row resilience analysis (expensive)</param>
        /// <param name="includeAiAnalysis">Optional: attach the drill insight (blast radius, partition risk, layout findings, analyst narrative)</param>
        [HttpPost("run")]
        public async Task<ActionResult<DrillReport>> RunSimulation(
            [FromBody] FailureRequest request,
            [FromQuery] bool includeResilienceAnalysis = false,
            [FromQuery] bool includeAiAnalysis = false)
        {
            if (request == null)
            {
                return BadRequest(new { error = "FailureRequest body is required" });
            }

            // Validate request based on failure type
            if (request.FailureType == FailureType.Nodes && (request.NodeNames == null || request.NodeNames.Count == 0))
            {
                return BadRequest(new { error = "NodeNames is required for Nodes failure type" });
            }

            if (request.FailureType != FailureType.Nodes && string.IsNullOrEmpty(request.Failure))
            {
                return BadRequest(new { error = "Failure value is required for AZ/Colo/Row failure types" });
            }

            var report = await _simulationService.RunSimulationAsync(request, includeResilienceAnalysis, includeAiAnalysis);

            return Ok(report);
        }

        /// <summary>
        /// GET /api/v1/simulation/results/{id}
        /// Retrieves cached simulation results by ID
        /// </summary>
        [HttpGet("results/{id}")]
        public async Task<ActionResult<ReadinessResult>> GetSimulationResult(string id)
        {
            var result = await _simulationService.GetSimulationResultAsync(id);

            if (result == null)
            {
                return NotFound(new { error = $"Simulation result '{id}' not found or expired" });
            }

            return Ok(result);
        }
    }
}
