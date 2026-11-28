using System.Net;
using System.Text;
using StarterKit.Models;
using DotBlaze;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace StarterKit.Tests;

[Collection("app")]
public class ErrorPageTest(ProductionErrorApp app) : IClassFixture<ProductionErrorApp>
{
    [Theory]
    [InlineData("/not-a-page", 404, "Page not found")]
    [InlineData("/_tests/errors/missing-model", 404, "Page not found")]
    [InlineData("/_tests/errors/forbidden", 403, "Access denied")]
    [InlineData("/_tests/errors/content", 403, "Access denied")]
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
        Assert.Contains(Assert.Single(response.Headers.GetValues("X-Request-Id")), html);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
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
            Assert.Contains("right back", await response.Content.ReadAsStringAsync());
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
        Assert.Equal("text/html", head.Content.Headers.ContentType?.MediaType);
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

    [Fact]
    public async Task A_broken_error_view_falls_back_without_exposing_details()
    {
        await using var broken = app.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddScoped<IViewRenderer, BrokenErrorRenderer>()));
        using var browser = broken.CreateClient();
        using var response = await browser.GetAsync("/not-a-page");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("404 | Request failed", await response.Content.ReadAsStringAsync());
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
            Assert.True(response.Headers.Contains("X-Request-Id"));
        }
    }

    [Fact]
    public async Task Testing_environment_keeps_exception_diagnostics()
    {
        await using var testing = app.WithWebHostBuilder(builder => builder.UseEnvironment("Testing"));
        using var browser = testing.CreateClient();
        browser.DefaultRequestHeaders.Accept.ParseAdd("text/html");
        using var response = await browser.GetAsync("/_tests/errors/boom");
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Private exception detail", await response.Content.ReadAsStringAsync());
        using var unavailable = await browser.GetAsync("/_tests/errors/status/503");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Contains("right back", await unavailable.Content.ReadAsStringAsync());
    }
}

public class ProductionErrorApp : StarterApp
{
    protected override void Settings(IDictionary<string, string?> settings)
    {
        base.Settings(settings);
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
    public async Task Throttled()
    {
        Response.StatusCode = 429;
        Response.Headers.RetryAfter = "60";
        Response.Headers["X-RateLimit-Remaining"] = "0";
        await Response.WriteAsync("429 | Native throttle response");
    }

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

public class ErrorStreamGate
{
    public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
}

public class BrokenErrorRenderer : IViewRenderer
{
    public Task<string> Render(string view, object? model = null) => throw new InvalidOperationException("Private renderer detail");
}
