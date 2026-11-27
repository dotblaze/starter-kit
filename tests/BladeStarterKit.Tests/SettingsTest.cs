using System.Net;
using BladeStarterKit.Models;
using DotBlaze;

namespace BladeStarterKit.Tests;

[Collection("app")]
public class SettingsTest(StarterApp app) : IClassFixture<StarterApp>
{
    async Task<HttpClient> SignUp(string email)
    {
        var browser = app.Browser();
        Assert.Equal("/dashboard", (await browser.Submit("/register", "/register", StarterApp.Registration(email))).Headers.Location?.OriginalString);
        Assert.Equal("/dashboard?verified=1", (await browser.GetAsync(app.MailLink(email, "/verify-email/"))).Headers.Location?.OriginalString);
        return browser;
    }

    [Theory]
    [InlineData("/settings/profile", "Profile information")]
    [InlineData("/settings/password", "Update password")]
    [InlineData("/settings/appearance", "Color theme")]
    public async Task Settings_require_login_and_render_inside_the_sidebar(string path, string heading)
    {
        using var guest = app.Browser();
        Assert.Equal("/login", (await guest.GetAsync(path)).Headers.Location?.OriginalString);
        using var browser = await SignUp($"{Guid.NewGuid():N}@example.com");
        var html = await browser.GetStringAsync(path);
        Assert.Contains(heading, html);
        Assert.Contains("Manage your profile and account settings", html);
        Assert.Contains("/logo.svg", html);
        Assert.Contains("aria-label=\"Settings\"", html);
        Assert.Contains("id=\"sidebar\"", html);
    }

    [Fact]
    public async Task Profile_updates_only_the_signed_in_user_and_keeps_verification_for_unchanged_email()
    {
        using var browser = await SignUp("profile@example.com");
        using var other = await SignUp("other-profile@example.com");
        var otherId = await app.Run(async () => (await User.Where(u => u.Email == "other-profile@example.com").FirstOrFail()).Id);
        var response = await browser.Submit("/settings/profile", "/settings/profile", new()
        {
            ["_method"] = "PATCH", ["Name"] = "Updated Name", ["Email"] = "profile@example.com", ["Id"] = otherId.ToString(),
        });
        Assert.Equal("/settings/profile", response.Headers.Location?.OriginalString);
        Assert.Contains("Profile updated.", await browser.GetStringAsync("/settings/profile"));
        await app.AssertDatabaseHas("users", new { Email = "profile@example.com", Name = "Updated Name" });
        await app.AssertDatabaseHas("users", new { Email = "other-profile@example.com", Name = "Test User" });
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Changing_email_requires_verification_again_and_rejects_the_old_link()
    {
        using var browser = await SignUp("old-address@example.com");
        var oldLink = app.MailLink("old-address@example.com", "/verify-email/");
        await app.Run(async () =>
        {
            await DB.Table("password_reset_tokens").Insert(new { Email = "old-address@example.com", Token = "old" });
            await DB.Table("password_reset_tokens").Insert(new { Email = "new-address@example.com", Token = "previous-owner" });
        });
        await browser.Submit("/settings/profile", "/settings/profile", new()
        {
            ["_method"] = "PATCH", ["Name"] = "Test User", ["Email"] = "new-address@example.com",
        });
        Assert.Equal("/verify-email", (await browser.GetAsync("/dashboard")).Headers.Location?.OriginalString);
        await app.AssertDatabaseMissing("password_reset_tokens", new { Email = "old-address@example.com" });
        await app.AssertDatabaseMissing("password_reset_tokens", new { Email = "new-address@example.com" });
        Assert.Contains("Your email address is unverified.", await browser.GetStringAsync("/settings/profile"));
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync(oldLink)).StatusCode);
        await browser.GetAsync(app.MailLink("new-address@example.com", "/verify-email/"));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Invalid_profile_data_and_duplicate_emails_do_not_change_the_account()
    {
        using var browser = await SignUp("valid-profile@example.com");
        using var other = await SignUp("taken@example.com");
        foreach (var email in new[] { "invalid", "taken@example.com" })
        {
            await browser.Submit("/settings/profile", "/settings/profile", new()
            {
                ["_method"] = "PATCH", ["Name"] = "", ["Email"] = email,
            });
            Assert.Contains("aria-invalid=\"true\"", await browser.GetStringAsync("/settings/profile"));
        }
        await app.AssertDatabaseHas("users", new { Email = "valid-profile@example.com", Name = "Test User" });
    }

    [Fact]
    public async Task Password_change_checks_current_password_confirmation_and_revokes_remembered_logins()
    {
        using var browser = await SignUp("password-settings@example.com");
        await app.Run(() => DB.Table("password_reset_tokens").Insert(new { Email = "password-settings@example.com", Token = "pending" }));
        using var remembered = app.Browser();
        var login = await remembered.Submit("/login", "/login", new()
        {
            ["Email"] = "password-settings@example.com", ["Password"] = "password123", ["Remember"] = "true",
        });
        var cookie = login.Headers.GetValues("Set-Cookie").First(v => v.StartsWith(".dotblaze.remember=")).Split(';')[0];
        var fields = new Dictionary<string, string>
        {
            ["_method"] = "PUT", ["CurrentPassword"] = "wrong-password", ["Password"] = "new-password-123", ["PasswordConfirmation"] = "new-password-123",
        };
        await browser.Submit("/settings/password", "/settings/password", fields);
        var invalid = await browser.GetStringAsync("/settings/password");
        Assert.Contains("The current password is incorrect.", invalid);
        Assert.DoesNotContain("value=\"wrong-password\"", invalid);
        fields["CurrentPassword"] = "password123";
        fields["PasswordConfirmation"] = "different";
        await browser.Submit("/settings/password", "/settings/password", fields);
        Assert.Contains("The passwords do not match.", await browser.GetStringAsync("/settings/password"));
        fields["PasswordConfirmation"] = fields["Password"];
        Assert.Equal("/settings/password", (await browser.Submit("/settings/password", "/settings/password", fields)).Headers.Location?.OriginalString);
        Assert.Contains("Password updated.", await browser.GetStringAsync("/settings/password"));
        await app.AssertDatabaseMissing("password_reset_tokens", new { Email = "password-settings@example.com" });

        using var raw = app.Server.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/dashboard");
        request.Headers.Add("Cookie", cookie);
        Assert.Equal("/login", (await raw.SendAsync(request)).Headers.Location?.OriginalString);

        using var guest = app.Browser();
        Assert.Equal("/login", (await guest.Submit("/login", "/login", new() { ["Email"] = "password-settings@example.com", ["Password"] = "password123" })).Headers.Location?.OriginalString);
        Assert.Equal("/dashboard", (await guest.Submit("/login", "/login", new() { ["Email"] = "password-settings@example.com", ["Password"] = "new-password-123" })).Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Deletion_requires_password_and_removes_only_the_owners_data()
    {
        using var browser = await SignUp("delete@example.com");
        using var other = await SignUp("keep@example.com");
        await app.Run(async () =>
        {
            foreach (var email in new[] { "delete@example.com", "keep@example.com" })
            {
                var user = await User.Where(u => u.Email == email).FirstOrFail();
                await user.CreateToken("test");
                await user.Notify(new AccountNotice());
                await DB.Table("password_reset_tokens").Insert(new { Email = email, Token = "test-token" });
            }
        });
        await browser.Submit("/settings/profile", "/settings/profile", new() { ["_method"] = "DELETE", ["DeletePassword"] = "wrong" });
        Assert.Contains("The provided password is incorrect.", await browser.GetStringAsync("/settings/profile"));
        await app.AssertDatabaseHas("users", new { Email = "delete@example.com" });
        Assert.Equal("/", (await browser.Submit("/settings/profile", "/settings/profile", new() { ["_method"] = "DELETE", ["DeletePassword"] = "password123" })).Headers.Location?.OriginalString);
        Assert.Equal("/login", (await browser.GetAsync("/settings/profile")).Headers.Location?.OriginalString);
        await app.AssertDatabaseMissing("users", new { Email = "delete@example.com" });
        await app.AssertDatabaseMissing("password_reset_tokens", new { Email = "delete@example.com" });
        await app.AssertDatabaseHas("users", new { Email = "keep@example.com" });
        await app.AssertDatabaseCount("personal_access_tokens", 1);
        await app.AssertDatabaseCount("notifications", 1);
    }

    [Theory]
    [InlineData("PATCH", "/settings/profile")]
    [InlineData("DELETE", "/settings/profile")]
    [InlineData("PUT", "/settings/password")]
    public async Task Settings_mutations_require_CSRF(string method, string path)
    {
        using var browser = await SignUp($"{Guid.NewGuid():N}@example.com");
        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = new FormUrlEncodedContent([]) };
        Assert.Equal(419, (int)(await browser.SendAsync(request)).StatusCode);
    }

    sealed class AccountNotice : Notification
    {
        public override string[] Via(object notifiable) => ["database"];
        public override object ToArray(object notifiable) => new { Message = "Account notice" };
    }
}
