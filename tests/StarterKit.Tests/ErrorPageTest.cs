using System.Net;
using System.Text;
using StarterKit.Models;
using DotBlaze;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace StarterKit.Tests;

[Collection("app")]
public class ErrorPageTest(ProductionErrorApp app) : IClassFixture<ProductionErrorApp>
{
    [Theory]
    [InlineData("/not-a-page", 404, "Page not found")]
    [InlineData("/_tests/errors/missing-model", 404, "Page not found")]
    [InlineData("/_tests/errors/forbidden", 403, "Access denied")]
    [InlineData("/_tests/errors/status/401", 401, "Authentication required")]
    [InlineData("/_tests/errors/status/400", 400, "Request failed")]
    [InlineData("/_tests/errors/status/422", 422, "Request failed")]
    [InlineData("/_tests/errors/status/502", 502, "Request failed")]
    [InlineData("/_tests/errors/boom", 500, "Something went wrong")]
    public async Task Browser_errors_render_Blade_and_keep_their_status(string path, int status, string title)
    {
        using var browser = app.Browser();
        using var response = await browser.GetAsync(path);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<h1", html);
        Assert.Contains(title, html);
        Assert.Contains("/logo.svg", html);
        Assert.Contains("Request ID:", html);
        Assert.DoesNotContain("Private", html);
        Assert.DoesNotContain("@include", html);
    }

    [Fact]
    public async Task CSRF_failures_and_throttled_responses_use_error_pages()
    {
        using var browser = app.Browser();
        using var expired = await browser.PostAsync("/login", new FormUrlEncodedContent([]));
        Assert.Equal(419, (int)expired.StatusCode);
        Assert.Contains("Page expired", await expired.Content.ReadAsStringAsync());
        using var throttled = await browser.GetAsync("/_tests/errors/throttled");
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.Equal("60", Assert.Single(throttled.Headers.GetValues("Retry-After")));
        Assert.Equal("0", Assert.Single(throttled.Headers.GetValues("X-RateLimit-Remaining")));
        Assert.Contains("Too many requests", await throttled.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("errors/503")]
    public async Task Maintenance_page_keeps_retry_headers_and_assets_available(string? render)
    {
        using var browser = app.Browser();
        await app.Run(() => Maintenance.Down(new MaintenanceOptions { Retry = 60, Render = render }));
        try
        {
            using var response = await browser.GetAsync("/");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("60", Assert.Single(response.Headers.GetValues("Retry-After")));
            Assert.Contains(render is null ? "Service Unavailable" : "right back", await response.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/logo.svg")).StatusCode);
        }
        finally { await app.Run(Maintenance.Up); }
    }

    [Fact]
    public async Task API_and_JSON_errors_are_preserved()
    {
        using var browser = app.Browser();
        using var json = await browser.GetAsync("/_tests/errors/json");
        Assert.Equal(422, (int)json.StatusCode);
        Assert.Equal("application/json", json.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Keep this JSON", await json.Content.ReadAsStringAsync());

        using var api = await browser.GetAsync("/api/not-a-route");
        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        Assert.Equal("application/json", api.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Not Found", await api.Content.ReadAsStringAsync());

        browser.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        using var csrf = await browser.PostAsync("/login", new FormUrlEncodedContent([]));
        Assert.Equal(419, (int)csrf.StatusCode);
        Assert.Equal("application/json", csrf.Content.Headers.ContentType?.MediaType);
        Assert.Contains("CSRF token mismatch", await csrf.Content.ReadAsStringAsync());
        using var forbidden = await browser.GetAsync("/_tests/errors/forbidden");
        Assert.Equal("application/json", forbidden.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Private authorization detail", await forbidden.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Upgrade_requests_keep_the_framework_response()
    {
        using var browser = app.Browser();
        browser.DefaultRequestHeaders.Add("Upgrade", "websocket");
        using var response = await browser.GetAsync("/not-a-page");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync());
        Assert.False(response.Headers.Contains("X-Request-Id"));
    }

    [Fact]
    public async Task HEAD_and_method_not_allowed_keep_HTTP_semantics()
    {
        using var browser = app.Browser();
        using var head = await browser.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/not-a-page"));
        Assert.Equal(HttpStatusCode.NotFound, head.StatusCode);
        Assert.Null(head.Content.Headers.ContentType);
        Assert.Equal("", await head.Content.ReadAsStringAsync());
        using var method = await browser.PutAsync("/login", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, method.StatusCode);
        Assert.Contains("POST", method.Content.Headers.Allow);
        Assert.Contains("405", await method.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Successful_responses_are_not_buffered()
    {
        using var browser = app.Browser();
        var gate = app.Services.GetRequiredService<ErrorStreamGate>();
        try
        {
            using var response = await browser.GetAsync("/_tests/errors/stream", HttpCompletionOption.ResponseHeadersRead)
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await using var body = await response.Content.ReadAsStreamAsync();
            var first = new byte[5];
            await body.ReadExactlyAsync(first).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal("first", Encoding.UTF8.GetString(first));
            gate.Continue.TrySetResult();
            using var reader = new StreamReader(body);
            Assert.Equal("second", await reader.ReadToEndAsync());
        }
        finally { gate.Continue.TrySetResult(); }
    }

    [Theory]
    [InlineData("/_tests/errors/suspended", "text/html", false)]
    [InlineData("/_tests/errors/suspended", "application/json", true)]
    [InlineData("/api/_tests/suspended", "text/html", true)]
    public async Task Application_handler_renders_safe_response_and_reports_once(string path, string accept, bool json)
    {
        var logs = new SuspensionLogs();
        await using var configured = app.WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        using var browser = configured.CreateClient();
        browser.DefaultRequestHeaders.Accept.ParseAdd(accept);
        using var response = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(json ? "application/json" : "text/html", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Your account has been suspended.", body);
        Assert.DoesNotContain("Private suspension reason", body);
        if (!json) Assert.Contains("Request ID:", body);
        var entry = Assert.Single(logs.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Private suspension reason", entry.Exception.Message);
    }

    [Fact]
    public async Task Explicit_error_bodies_are_not_replaced()
    {
        using var browser = app.Browser();
        using var response = await browser.GetAsync("/_tests/errors/content");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Private native body", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Framework_custom_exception_renderers_are_respected()
    {
        await app.Run(() =>
        {
            DotBlaze.Exceptions.Render<CustomErrorException>((_, _) =>
                Results.Content("Custom framework response", "text/html", statusCode: 418));
            return Task.CompletedTask;
        });
        using var browser = app.Browser();
        using var response = await browser.GetAsync("/_tests/errors/custom");
        Assert.Equal(418, (int)response.StatusCode);
        Assert.Equal("Custom framework response", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Nonstandard_renderer_uses_framework_fallback_without_exposing_details()
    {
        await using var broken = app.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddScoped<IViewRenderer, BrokenErrorRenderer>()));
        using var browser = broken.CreateClient();
        using var response = await browser.GetAsync("/not-a-page");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("404 | Not Found", html);
        Assert.DoesNotContain("Private", html);
    }

    [Theory]
    [InlineData("Testing", false)]
    [InlineData("Production", true)]
    public async Task Explicit_debug_configuration_overrides_environment(string environment, bool debug)
    {
        await using var configured = app.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["app:debug"] = debug.ToString() }));
        });
        using var browser = configured.CreateClient();
        browser.DefaultRequestHeaders.Accept.ParseAdd("text/html");
        using var response = await browser.GetAsync("/_tests/errors/boom");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        if (debug) Assert.Contains("Private exception detail", html);
        else
        {
            Assert.Contains("Something went wrong", html);
            Assert.DoesNotContain("Private exception detail", html);
            Assert.Contains("Request ID:", html);
        }
    }

    [Fact]
    public async Task Testing_with_debug_enabled_keeps_exception_diagnostics()
    {
        await using var testing = app.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["app:debug"] = "true" }));
        });
        using var browser = testing.CreateClient();
        browser.DefaultRequestHeaders.Accept.ParseAdd("text/html");
        using var response = await browser.GetAsync("/_tests/errors/boom");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Private exception detail", await response.Content.ReadAsStringAsync());
        using var unavailable = await browser.GetAsync("/_tests/errors/status/503");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Contains("Service Unavailable", await unavailable.Content.ReadAsStringAsync());
    }
}

public class ProductionErrorApp : StarterApp
{
    protected override void Settings(IDictionary<string, string?> settings)
    {
        base.Settings(settings);
        settings["app:debug"] = "false";
        settings["app:maintenance:driver"] = "cache";
        settings["app:maintenance:store"] = "memory";
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseEnvironment("Production");
        builder.ConfigureServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(ErrorTestController).Assembly);
            services.AddSingleton<ErrorStreamGate>();
        });
    }
}

// These endpoints are added only by the test factory.
[Microsoft.AspNetCore.Mvc.Route("/_tests/errors")]
public class ErrorTestController(ErrorStreamGate gate) : ControllerBase
{
    [HttpGet("status/{code:int}")]
    public IActionResult Status(int code) => StatusCode(code);

    [HttpGet("suspended")]
    [HttpGet("/api/_tests/suspended")]
    public IActionResult Suspended() => throw new StarterKit.Exceptions.AccountSuspendedException("Private suspension reason");

    [HttpGet("custom")]
    public IActionResult Custom() => throw new CustomErrorException();

    [HttpGet("boom")]
    public IActionResult Boom() => throw new InvalidOperationException("Private exception detail");

    [HttpGet("forbidden")]
    public IActionResult Forbidden() => throw new AuthorizationException("Private authorization detail");

    [HttpGet("missing-model")]
    public IActionResult MissingModel() => throw new ModelNotFoundException(typeof(User), -1);

    [HttpGet("content")]
    public IActionResult WithContent() => new ContentResult { StatusCode = 403, ContentType = "text/plain", Content = "Private native body" };

    [HttpGet("json")]
    public IActionResult JsonError() => StatusCode(422, new { message = "Keep this JSON" });

    [HttpGet("throttled")]
    public IActionResult Throttled() => throw new HttpException(429, headers: new Dictionary<string, string>
    {
        ["Retry-After"] = "60",
        ["X-RateLimit-Remaining"] = "0",
    });

    [HttpGet("stream")]
    public async Task Stream()
    {
        Response.ContentType = "text/plain";
        await Response.WriteAsync("first");
        await Response.Body.FlushAsync();
        await gate.Continue.Task.WaitAsync(HttpContext.RequestAborted);
        await Response.WriteAsync("second");
    }
}

public sealed class SuspensionLogs : ILoggerProvider, ILogger
{
    public System.Collections.Concurrent.ConcurrentQueue<(LogLevel Level, Exception Exception)> Entries { get; } = new();
    public ILogger CreateLogger(string categoryName) => this;
    public bool IsEnabled(LogLevel logLevel) => true;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public void Dispose() { }
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (exception is StarterKit.Exceptions.AccountSuspendedException) Entries.Enqueue((logLevel, exception));
    }
}

public class CustomErrorException : Exception;

public class ErrorStreamGate
{
    public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

public class BrokenErrorRenderer : IViewRenderer
{
    public Task<string> Render(string view, object? model = null) => throw new InvalidOperationException("Private renderer detail");
}
