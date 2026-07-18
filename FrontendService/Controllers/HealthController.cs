using Microsoft.AspNetCore.Mvc;
using FrontendService.Models;

namespace FrontendService.Controllers
{
    [Route("api/v1/[controller]")]
    public class HealthController : Controller
    {
        /// <summary>
        /// Health check endpoint. Returns the current service status.
        /// </summary>
        [HttpGet("")]
        public IActionResult GetHealth()
        {
            var healthData = new
            {
                Status = "Healthy",
                Timestamp = System.DateTime.UtcNow,
                ServiceName = "FrontendService",
                Version = "1.0.0"
            };

            return Ok(ApiResponse<object>.SuccessResponse(healthData, "Service is healthy"));
        }
    }
}
