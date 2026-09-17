using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using FrontendService.Data;
using FrontendService.Engine;
using FrontendService.Engine.Analysis;
using FrontendService.Engine.Placement;
using FrontendService.HealthChecks;
using FrontendService.Services;
using FrontendService.Services.Ai;
using FrontendService.Services.Kusto;
using ResilienceDrill.Models.Kusto;
using ResilienceDrill.Models.Stores;

namespace FrontendService
{
    public class Startup
    {
        private readonly IConfiguration _configuration;

        public Startup(IConfiguration configuration)
        {
            _configuration = configuration;
        }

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

            // Register cluster data provider (used by the in-memory store fallback)
            services.AddSingleton<SampleClusterProvider>();

            // Select the store implementations. When running inside a Service Fabric
            // cluster set "UseStatefulStores=true" to route through Service Remoting;
            // otherwise fall back to in-memory implementations (local/dev/tests).
            var useStatefulStores =
                _configuration?.GetValue<bool>("UseStatefulStores") ?? false;
            if (useStatefulStores)
            {
                services.AddSingleton<IClusterStore, RemotingClusterStore>();
                services.AddSingleton<IReportStore, RemotingReportStore>();
            }
            else
            {
                services.AddSingleton<IClusterStore, InMemoryClusterStore>();
                services.AddSingleton<IReportStore, InMemoryReportStore>();
            }

            // Register engine components
            services.AddSingleton<FailureInjectionEngine>();
            services.AddSingleton<ReadinessCalculator>();
            services.AddSingleton<ResilienceScopeAnalyzer>();
            services.AddSingleton<DrillReportGenerator>();

            // Drill analysis: deterministic fact engine + analyst narrative.
            // The rule-based analyst is always registered so the endpoints work with
            // no AI provider configured; swap it for an LLM-backed IDrillAnalyst later.
            services.AddSingleton<BlastRadiusAnalyzer>();
            services.AddSingleton<PartitionRiskAnalyzer>();
            services.AddSingleton<PlacementQualityAnalyzer>();
            services.AddSingleton<DrillInsightBuilder>();
            services.AddSingleton<DrillAnalysisPromptBuilder>();
            services.AddSingleton<IDrillAnalyst, RuleBasedDrillAnalyst>();

            // Register replica placement strategies + topology builder/validator
            services.AddSingleton<IReplicaPlacementStrategy, MaxAZSpreadPlacementStrategy>();
            services.AddSingleton<IReplicaPlacementStrategy, PackByColoPlacementStrategy>();
            services.AddSingleton<IReplicaPlacementStrategy, RandomPlacementStrategy>();
            services.AddSingleton<ClusterBuilder>();
            services.AddSingleton<ClusterSpecValidator>();
            services.AddSingleton<ClusterManifestImporter>();

            // Real-cluster import. Sources default to the offline JSON fixtures so
            // the feature is fully usable without Kusto access; set
            // ClusterImport:UseKusto=true to query Kusto instead.
            services.Configure<ClusterImportOptions>(
                _configuration?.GetSection(ClusterImportOptions.SectionName)
                    ?? new ConfigurationBuilder().Build().GetSection(ClusterImportOptions.SectionName));
            services.AddSingleton<OfflineKustoDataLocator>();
            services.AddSingleton<KustoClusterImporter>();
            services.AddSingleton<ClusterCatalogService>();

            var useKusto =
                _configuration?.GetValue<bool>($"{ClusterImportOptions.SectionName}:UseKusto") ?? false;
            if (useKusto)
            {
                services.AddSingleton<IKustoAccessTokenProvider, AzureIdentityKustoAccessTokenProvider>();
                services.AddSingleton<KustoQueryExecutor>();
                services.AddSingleton<IClusterCatalogSource, KustoClusterCatalogSource>();
                services.AddSingleton<IPartitionSnapshotSource, KustoPartitionSnapshotSource>();
            }
            else
            {
                services.AddSingleton<IClusterCatalogSource, OfflineClusterCatalogSource>();
                services.AddSingleton<IPartitionSnapshotSource, OfflinePartitionSnapshotSource>();
            }

            // Read-only SF upgrade progress provider (observability)
            services.AddSingleton<IUpgradeStatusProvider, UpgradeStatusProvider>();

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
            // Serve static files from wwwroot (React SPA).
            // The SPA assets use deterministic (non-hashed) filenames so browsers would
            // cache them indefinitely and miss redeploys. Force revalidation with
            // "no-cache" (ETag/Last-Modified round-trip): unchanged files return 304,
            // changed files are re-fetched — so a normal refresh always shows the latest.
            app.UseStaticFiles(new Microsoft.AspNetCore.Builder.StaticFileOptions
            {
                OnPrepareResponse = ctx =>
                {
                    ctx.Context.Response.Headers["Cache-Control"] = "no-cache, must-revalidate";
                }
            });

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
