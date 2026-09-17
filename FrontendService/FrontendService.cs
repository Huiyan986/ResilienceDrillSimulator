using System;
using System.Collections.Generic;
using System.Fabric;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.HttpSys;
using Microsoft.Extensions.Configuration;
using Microsoft.ServiceFabric.Services.Communication.Runtime;
using Microsoft.ServiceFabric.Services.Runtime;

namespace FrontendService
{
    /// <summary>
    /// An instance of this class is created for each service instance by the Service Fabric runtime.
    /// </summary>
    internal sealed class FrontendService : StatelessService
    {
        public FrontendService(StatelessServiceContext context)
            : base(context)
        { }

        /// <summary>
        /// Optional override to create listeners for this service instance.
        /// Implements HTTP listener for ASP.NET Core.
        /// </summary>
        /// <returns>A collection of listeners.</returns>
        protected override IEnumerable<ServiceInstanceListener> CreateServiceInstanceListeners()
        {
            return new ServiceInstanceListener[]
            {
                new ServiceInstanceListener(
                    context => new HttpSysCommunicationListener(context),
                    "HttpListener")
            };
        }

        /// <summary>
        /// This is the main entry point for your service instance.
        /// For a stateless service, RunAsync is optional and used for background operations.
        /// </summary>
        protected override async Task RunAsync(CancellationToken cancellationToken)
        {
            ServiceEventSource.Current.ServiceMessage(
                this.Context,
                "FrontendService is running. HTTP listener is active.");

            // Keep the service alive and listen for cancellation
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
    }

    /// <summary>
    /// Communication listener that creates an HttpSys server for ASP.NET Core.
    /// </summary>
    internal sealed class HttpSysCommunicationListener : ICommunicationListener
    {
        private readonly StatelessServiceContext _serviceContext;
        private IWebHost? _webHost;

        public HttpSysCommunicationListener(StatelessServiceContext serviceContext)
        {
            _serviceContext = serviceContext;
        }

        public Task<string> OpenAsync(CancellationToken cancellationToken)
        {
            try
            {
                const int port = 8081;

                _webHost = new WebHostBuilder()
                    .UseHttpSys(options =>
                    {
                        options.UrlPrefixes.Add($"http://+:{port}");
                        options.MaxConnections = null;
                    })
                    .ConfigureAppConfiguration((ctx, config) =>
                    {
                        // WebHostBuilder does not load configuration files by default,
                        // so wire them explicitly. Environment variables win, which lets
                        // secrets such as the Kusto token stay out of source control.
                        config
                            .SetBasePath(AppContext.BaseDirectory)
                            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
                            .AddJsonFile(
                                $"appsettings.{ctx.HostingEnvironment.EnvironmentName}.json",
                                optional: true,
                                reloadOnChange: false)
                            .AddEnvironmentVariables();
                    })
                    .UseStartup<Startup>()
                    .Build();

                _webHost.Start();

                var publishAddress = $"http://{_serviceContext.NodeContext.IPAddressOrFQDN}:{port}";
                ServiceEventSource.Current.ServiceMessage(
                    _serviceContext,
                    "Listening on {0}",
                    publishAddress);

                return Task.FromResult(publishAddress);
            }
            catch (Exception e)
            {
                ServiceEventSource.Current.ServiceHostInitializationFailed(e.ToString());
                throw;
            }
        }

        public Task CloseAsync(CancellationToken cancellationToken)
        {
            ServiceEventSource.Current.ServiceMessage(_serviceContext, "Closing HTTP listener");

            if (_webHost is not null)
            {
                return _webHost.StopAsync(cancellationToken);
            }

            return Task.CompletedTask;
        }

        public void Abort()
        {
            ServiceEventSource.Current.ServiceMessage(_serviceContext, "Aborting HTTP listener");
            _webHost?.Dispose();
        }
    }
}
