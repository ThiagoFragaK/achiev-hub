using achiev_hub.Server.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace achiev_hub.Server.Tests.Security;

public class SecurityHeadersMiddlewareTests
{
    [Fact]
    public async Task Adds_baseline_security_headers()
    {
        var context = new DefaultHttpContext();
        var middleware = new SecurityHeadersMiddleware(
            _ => Task.CompletedTask,
            new FakeEnv { EnvironmentName = Environments.Production });

        await middleware.InvokeAsync(context);

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"]);
        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("object-src 'none'", csp);
        Assert.Contains("style-src 'self' 'unsafe-inline'", csp);
        Assert.Contains("https://avatars.steamstatic.com", csp);
    }

    [Fact]
    public async Task Sets_no_store_on_api_paths_without_authentication()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/games";
        var middleware = new SecurityHeadersMiddleware(
            _ => Task.CompletedTask,
            new FakeEnv { EnvironmentName = Environments.Development });

        await middleware.InvokeAsync(context);

        Assert.Equal("no-store", context.Response.Headers["Cache-Control"]);
    }

    private sealed class FakeEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
