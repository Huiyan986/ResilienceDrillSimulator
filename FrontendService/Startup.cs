using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using FrontendService.Data;
using FrontendService.Engine;
using FrontendService.HealthChecks;
using FrontendService.Services;

namespace FrontendService
{
    public class Startup
    {
        public void ConfigureServices(IServiceCollection services)
        {
            // Register MVC services
            services.AddMvc();

            // Add memory cache for caching simulation data
            services.AddMemoryCache();

            // Register custom caching service
            services.AddSingleton<ISimulationCache, SimulationMemoryCache>();

            // Register uptime source for the health endpoint (singleton = process lifetime)
            services.AddSingleton<IAppUptime, AppUptime>();

            // Register cluster data provider
            services.AddSingleton<SampleClusterProvider>();

            // Register engine components
            services.AddSingleton<FailureInjectionEngine>();
            services.AddSingleton<ReadinessCalculator>();
            services.AddSingleton<ResilienceScopeAnalyzer>();
            services.AddSingleton<DrillReportGenerator>();

            // Register simulation orchestration service
            services.AddSingleton<ISimulationService, SimulationService>();

            // Register health checks for readiness probing.
            // Liveness uses no checks (see /health/live below); readiness runs the
            // dependency checks tagged "ready".
            services.AddHealthChecks()
                .AddCheck<ClusterHealthCheck>("cluster", tags: new[] { "ready" })
                .AddCheck<SimulationCacheHealthCheck>("cache", tags: new[] { "ready" });
        }

        public void Configure(IApplicationBuilder app, IHostingEnvironment env)
        {
            // Serve static files from wwwroot (React SPA)
            app.UseStaticFiles();

            // Enable endpoint routing (required by MapHealthChecks / MapControllers)
            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                // API controllers (attribute-routed)
                endpoints.MapControllers();

                // Liveness: the process is up and the pipeline responds.
                // No dependency checks run, so this stays fast and only fails if the
                // host itself is broken.
                endpoints.MapHealthChecks("/health/live", new HealthCheckOptions
                {
                    Predicate = _ => false,
                    ResponseWriter = HealthCheckResponseWriter.WriteResponse
                });

                // Readiness: run the dependency checks tagged "ready" to decide
                // whether this instance should receive traffic.
                endpoints.MapHealthChecks("/health/ready", new HealthCheckOptions
                {
                    Predicate = check => check.Tags.Contains("ready"),
                    ResponseWriter = HealthCheckResponseWriter.WriteResponse
                });

                // Aggregate: run all registered checks.
                endpoints.MapHealthChecks("/health", new HealthCheckOptions
                {
                    ResponseWriter = HealthCheckResponseWriter.WriteResponse
                });

                // Fallback to index.html for SPA client-side routing.
                endpoints.MapFallbackToFile("/index.html");
            });
        }
    }
}
