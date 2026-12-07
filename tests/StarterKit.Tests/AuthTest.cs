using System.Net;
using System.Text.RegularExpressions;
using DotBlaze;
using DotBlaze.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace StarterKit.Tests;

[Collection("app")]
public class AuthTest(StarterApp app) : IClassFixture<StarterApp>
{
    [Theory]
    [InlineData("/", "Let's get started")]
    [InlineData("/login", "Log in")]
    [InlineData("/register", "Register")]
    [InlineData("/forgot-password", "Forgot your password?")]
    [InlineData("/reset-password/example?email=user%40example.com", "Reset password")]
    public async Task Public_pages_render_the_Blade_layout(string path, string heading)
    {
        using var browser = app.Browser();
        var html = await browser.GetStringAsync(path);
        Assert.Contains(heading, html);
        Assert.Contains("Skip to content", html);
        Assert.Contains("/build/app.css", html);
        Assert.Contains("/css/ui.widgets.css?v=", html);
        Assert.Contains("/js/ui.bundle.js?v=", html);
        Assert.Contains("/_live/live.js?v=", html);
        Assert.DoesNotContain("/build/alpine.js", html);
        Assert.DoesNotContain("@extends", html);
        Assert.DoesNotContain("@yield", html);
    }

    [Theory]
    [InlineData("/dashboard")]
    [InlineData("/verify-email")]
    [InlineData("/confirm-password")]
    public async Task Protected_pages_send_guests_to_login(string path)
    {
        using var browser = app.Browser();
        Assert.Equal("/login", (await browser.GetAsync(path)).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Validation_preserves_input_but_never_passwords()
    {
        using var browser = app.Browser();
        var fields = StarterApp.Registration("invalid-email");
        fields["Name"] = "<script>alert(1)</script>";
        fields["Password"] = "short";
        fields["PasswordConfirmation"] = "different";
        var response = await browser.Submit("/register", "/register", fields);
        Assert.Equal("/register", response.Headers.Location?.OriginalString);
        var html = await browser.GetStringAsync("/register");
        Assert.Contains("value=\"invalid-email\"", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.DoesNotContain("value=\"short\"", html);
        Assert.Contains("aria-invalid=\"true\"", html);
        await app.AssertDatabaseMissing("users", new { Email = "invalid-email" });
    }

    [Fact]
    public async Task Registration_verification_login_and_logout_work_together()
    {
        using var browser = app.Browser();
        var registered = await browser.Submit("/register", "/register", StarterApp.Registration("welcome@example.com"));
        Assert.Equal("/dashboard", registered.Headers.Location?.OriginalString);
        Assert.Equal("/verify-email", (await browser.GetAsync("/dashboard")).Headers.Location?.OriginalString);
        Assert.Contains("Verify your email address", await browser.GetStringAsync("/verify-email"));

        var link = app.MailLink("welcome@example.com", "/verify-email/");
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync(link.Replace("/verify-email/", "/verify-email/9"))).StatusCode);
        Assert.Equal("/dashboard?verified=1", (await browser.GetAsync(link)).Headers.Location?.OriginalString);
        var dashboard = await browser.GetStringAsync("/dashboard");
        Assert.Contains("Welcome back, Test User.", dashboard);
        Assert.Contains("welcome@example.com", dashboard);
        Assert.Contains("Your email address has been verified.", dashboard);
        Assert.Equal("/dashboard", (await browser.GetAsync("/login")).Headers.Location?.OriginalString);

        Assert.Equal("/", (await browser.Submit("/dashboard", "/logout", [])).Headers.Location?.OriginalString);
        Assert.Equal("/login", (await browser.GetAsync("/dashboard")).Headers.Location?.OriginalString);
        var login = await browser.Submit("/login", "/login", new()
        {
            ["Email"] = "welcome@example.com", ["Password"] = "password123", ["Remember"] = "true",
        });
        Assert.Equal("/dashboard", login.Headers.Location?.OriginalString);
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith(".dotblaze.remember=") && value.Contains("expires="));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_email_is_rejected()
    {
        using var first = app.Browser();
        await first.Submit("/register", "/register", StarterApp.Registration("duplicate@example.com"));
        using var second = app.Browser();
        Assert.Equal("/register", (await second.Submit("/register", "/register", StarterApp.Registration("duplicate@example.com"))).Headers.Location?.OriginalString);
        Assert.Contains("This email is already registered.", await second.GetStringAsync("/register"));
    }

    [Fact]
    public async Task Password_reset_requires_the_emailed_token_and_invalidates_it_after_use()
    {
        using var owner = app.Browser();
        await owner.Submit("/register", "/register", StarterApp.Registration("reset@example.com"));
        await owner.GetAsync(app.MailLink("reset@example.com", "/verify-email/"));
        await owner.Submit("/dashboard", "/logout", []);

        using var browser = app.Browser();
        await browser.Submit("/forgot-password", "/forgot-password", new() { ["Email"] = "reset@example.com" });
        Assert.Contains("We have emailed your password reset link.", await browser.GetStringAsync("/forgot-password"));
        var link = app.MailLink("reset@example.com", "/reset-password/");
        var token = link["/reset-password/".Length..link.IndexOf('?')];
        var fields = new Dictionary<string, string>
        {
            ["Token"] = "invalid", ["Email"] = "reset@example.com",
            ["Password"] = "new-password-123", ["PasswordConfirmation"] = "new-password-123",
        };
        Assert.Equal(link, (await browser.Submit(link, "/reset-password", fields)).Headers.Location?.OriginalString);
        fields["Token"] = token;
        Assert.Equal("/login", (await browser.Submit(link, "/reset-password", fields)).Headers.Location?.OriginalString);
        Assert.Contains("Your password has been reset.", await browser.GetStringAsync("/login"));
        Assert.Equal(link, (await browser.Submit(link, "/reset-password", fields)).Headers.Location?.OriginalString);
        Assert.Equal("/login", (await browser.Submit("/login", "/login", new()
        {
            ["Email"] = "reset@example.com", ["Password"] = "password123",
        })).Headers.Location?.OriginalString);
        Assert.Equal("/dashboard", (await browser.Submit("/login", "/login", new()
        {
            ["Email"] = "reset@example.com", ["Password"] = "new-password-123",
        })).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Repeated_failed_logins_are_throttled()
    {
        using var owner = app.Browser();
        await owner.Submit("/register", "/register", StarterApp.Registration("locked@example.com"));
        using var browser = app.Browser();
        for (var i = 0; i < 5; i++)
            await browser.Submit("/login", "/login", new() { ["Email"] = "locked@example.com", ["Password"] = "wrong-password" });
        var response = await browser.Submit("/login", "/login", new() { ["Email"] = "locked@example.com", ["Password"] = "password123" });
        Assert.Equal("/login", response.Headers.Location?.OriginalString);
        Assert.Contains("Too many login attempts.", await browser.GetStringAsync("/login"));
    }

    [Fact]
    public async Task Verification_email_can_be_resent_and_is_throttled()
    {
        using var browser = app.Browser();
        await browser.Submit("/register", "/register", StarterApp.Registration("resend@example.com"));
        for (var i = 0; i < 6; i++)
            Assert.Equal(HttpStatusCode.Redirect, (await browser.Submit("/verify-email", "/email/verification-notification", [])).StatusCode);
        Assert.Contains("A new verification link has been sent", await browser.GetStringAsync("/verify-email"));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await browser.Submit("/verify-email", "/email/verification-notification", [])).StatusCode);
    }

    [Theory]
    [InlineData("/register")]
    [InlineData("/login")]
    [InlineData("/logout")]
    [InlineData("/forgot-password")]
    public async Task State_changing_requests_require_a_CSRF_token(string path)
    {
        using var browser = app.Browser();
        Assert.Equal(419, (int)(await browser.PostAsync(path, new FormUrlEncodedContent(StarterApp.Registration("csrf@example.com")))).StatusCode);
    }

    [Fact]
    public async Task Confirm_password_validates_the_current_password()
    {
        using var browser = app.Browser();
        await browser.Submit("/register", "/register", StarterApp.Registration("confirm@example.com"));
        await browser.GetAsync(app.MailLink("confirm@example.com", "/verify-email/"));
        await browser.Submit("/confirm-password", "/confirm-password", new() { ["Password"] = "wrong-password" });
        Assert.Contains("The provided password is incorrect.", await browser.GetStringAsync("/confirm-password"));
        Assert.Equal("/dashboard", (await browser.Submit("/confirm-password", "/confirm-password", new() { ["Password"] = "password123" })).Headers.Location?.OriginalString);
    }
}

public class StarterApp : TestApp<Program>, IAsyncLifetime
{
    public Task InitializeAsync() => RefreshDatabase();
    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;
    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public string MailLink(string email, string prefix)
    {
        var mail = Services.GetRequiredService<ArrayTransport>().Messages.Last(m => m.To.Mailboxes.Any(a => a.Address == email));
        var match = Regex.Match(mail.TextBody ?? "", $@"http://localhost({Regex.Escape(prefix)}\S*)");
        Assert.True(match.Success, $"Missing {prefix} link in email: {mail.TextBody}");
        return match.Groups[1].Value;
    }

    public static Dictionary<string, string> Registration(string email) => new()
    {
        ["Name"] = "Test User", ["Email"] = email, ["Password"] = "password123", ["PasswordConfirmation"] = "password123",
    };
}

[CollectionDefinition("app", DisableParallelization = true)]
public class AppCollection;

public static class BrowserExtensions
{
    public static async Task<HttpResponseMessage> Submit(this HttpClient browser, string page, string action, Dictionary<string, string> fields)
    {
        var html = await browser.GetStringAsync(page);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        using var request = new HttpRequestMessage(HttpMethod.Post, action)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = token }),
        };
        request.Headers.Referrer = new Uri(browser.BaseAddress!, page);
        return await browser.SendAsync(request);
    }
}
