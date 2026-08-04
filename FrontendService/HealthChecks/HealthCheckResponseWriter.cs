using System;
using System.Linq;
using System.Net.Mime;
using System.Text.Json;
using System.Threading.Tasks;
using FrontendService.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FrontendService.HealthChecks
{
    /// <summary>
    /// Writes health check reports using the project's unified <see cref="ApiResponse{T}"/>
    /// envelope so health endpoints stay consistent with the rest of the API.
    /// </summary>
    public static class HealthCheckResponseWriter
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public static Task WriteResponse(HttpContext context, HealthReport report)
        {
            context.Response.ContentType = MediaTypeNames.Application.Json;

            var payload = new
            {
                Status = report.Status.ToString(),
                Timestamp = DateTime.UtcNow,
                ServiceName = "FrontendService",
                Version = "1.0.0",
                TotalDurationMs = report.TotalDuration.TotalMilliseconds,
                Checks = report.Entries.Select(entry => new
                {
                    Name = entry.Key,
                    Status = entry.Value.Status.ToString(),
                    entry.Value.Description,
                    DurationMs = entry.Value.Duration.TotalMilliseconds,
                    Error = entry.Value.Exception?.Message
                })
            };

            ApiResponse<object> response;
            if (report.Status == HealthStatus.Unhealthy)
            {
                response = ApiResponse<object>.ErrorResponse(
                    "SERVICE_UNHEALTHY", "One or more health checks reported Unhealthy");
                response.Data = payload;
            }
            else
            {
                var message = report.Status == HealthStatus.Degraded
                    ? "Service is degraded"
                    : "Service is healthy";
                response = ApiResponse<object>.SuccessResponse(payload, message);
            }

            return context.Response.WriteAsync(JsonSerializer.Serialize(response, SerializerOptions));
        }
    }
}
