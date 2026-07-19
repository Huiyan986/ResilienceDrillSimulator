// FrontendService.Tests/Integration/ApiTestServerFixture.cs
using System;
using System.Net.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;

namespace FrontendService.Tests.Integration;

/// <summary>
/// Hosts FrontendService.Startup in-memory via TestServer (no HttpSys / no SF cluster).
/// </summary>
internal sealed class ApiTestServerFixture : IDisposable
{
    public TestServer Server { get; }
    public HttpClient Client { get; }

    public ApiTestServerFixture()
    {
        var builder = new WebHostBuilder()
            .UseStartup<FrontendService.Startup>();

        Server = new TestServer(builder);
        Client = Server.CreateClient();
    }

    public void Dispose()
    {
        Client.Dispose();
        Server.Dispose();
    }
}