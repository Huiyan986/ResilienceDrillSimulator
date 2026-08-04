// FrontendService.Tests/Integration/ApiTestServerFixture.cs
using System;
using System.Net.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;

namespace FrontendService.Tests.Integration;

/// <summary>
/// Hosts FrontendService.Startup in-memory via TestServer (no HttpSys / no SF cluster).
/// </summary>
internal sealed class ApiTestServerFixture : IDisposable
{
    private readonly IHost _host;

    public TestServer Server { get; }
    public HttpClient Client { get; }

    public ApiTestServerFixture()
    {
        // ASP.NET Core 3.0+ pattern: build a generic host configured to use TestServer.
        _host = new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder
                    .UseTestServer()
                    .UseStartup<FrontendService.Startup>();
            })
            .Build();
        _host.Start();

        Server = _host.GetTestServer();
        Client = Server.CreateClient();
    }

    public void Dispose()
    {
        Client.Dispose();
        _host.Dispose();
    }
}