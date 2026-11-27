using System.Net;

namespace BladeStarterKit.Tests;

[Collection("app")]
public class MiddlewareTest(StarterApp app) : IClassFixture<StarterApp>
{
    [Fact]
    public async Task Request_id_middleware_runs_on_the_home_route_and_continues_to_the_controller()
    {
        using var browser = app.Browser();
        browser.DefaultRequestHeaders.Add("X-Request-Id", "client-supplied-id");

        using var first = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains("Let's get started", await first.Content.ReadAsStringAsync());
        var requestId = Assert.Single(first.Headers.GetValues("X-Request-Id"));
        Assert.False(string.IsNullOrWhiteSpace(requestId));
        Assert.NotEqual("client-supplied-id", requestId);

        using var second = await browser.GetAsync("/");
        Assert.NotEqual(requestId, Assert.Single(second.Headers.GetValues("X-Request-Id")));

        using var login = await browser.GetAsync("/login");
        Assert.False(login.Headers.Contains("X-Request-Id"));
    }
}
