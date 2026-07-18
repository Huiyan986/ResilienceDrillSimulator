using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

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
        }

        public void Configure(IApplicationBuilder app, IHostingEnvironment env)
        {
            // Serve static files from wwwroot (React SPA)
            app.UseStaticFiles();

            // Configure routing for API endpoints
            app.UseMvc();

            // Fallback to index.html for SPA routing
            app.Use(async (context, next) =>
            {
                await next();
                if (context.Response.StatusCode == 404 && !System.IO.Path.HasExtension(context.Request.Path.Value))
                {
                    context.Request.Path = "/index.html";
                    await next();
                }
            });
        }
    }
}
