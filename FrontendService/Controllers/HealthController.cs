using System;
using Microsoft.AspNetCore.Mvc;
using FrontendService.Services;

namespace FrontendService.Controllers
{
    /// <summary>
    /// Service health/status endpoint
    /// </summary>
    [Route("api/v1/[controller]")]
    [ApiController]
    public class HealthController : ControllerBase
    {
        private readonly IAppUptime _uptime;

        public HealthController(IAppUptime uptime)
        {
            _uptime = uptime;
        }

        /// <summary>
        /// GET /api/v1/health
        /// Returns the service status and uptime.
        /// </summary>
        [HttpGet]
        public IActionResult GetHealth()
        {
            return Ok(new
            {
                status = "Healthy",
                startedAtUtc = _uptime.StartedAtUtc,
                uptime = _uptime.Uptime.ToString(),
                uptimeSeconds = _uptime.Uptime.TotalSeconds,
                timestamp = DateTime.UtcNow
            });
        }
    }
}
