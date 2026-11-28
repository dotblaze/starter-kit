using System.Net;
using DotBlaze;
using StarterKit.Enums;
using StarterKit.Models;

namespace StarterKit.Tests;

[Collection("app")]
public class UsersTest(StarterApp app) : IClassFixture<StarterApp>
{
    async Task<(HttpClient Browser, User User)> Login(Role role)
    {
        var user = await app.Run(() => User.Factory().State(u => u.Role = role).Create());
        var browser = app.Browser();
        var response = await browser.Submit("/login", "/login", new() { ["Email"] = user.Email, ["Password"] = "password" });
        Assert.Equal("/dashboard", response.Headers.Location?.OriginalString);
        return (browser, user);
    }

    static Dictionary<string, string> Fields(string email) => new()
    {
        ["Name"] = "Managed User", ["Email"] = email, ["Role"] = "user",
        ["Password"] = "password123", ["PasswordConfirmation"] = "password123",
    };

    [Fact]
    public async Task All_user_routes_require_admin_and_menu_is_hidden_from_users()
    {
        using var guest = app.Browser();
        Assert.Equal("/login", (await guest.GetAsync("/users")).Headers.Location?.OriginalString);
        var (browser, user) = await Login(Role.User);
        using (browser)
        {
            Assert.DoesNotContain("href=\"/users\"", await browser.GetStringAsync("/dashboard"));
            foreach (var path in new[] { "/users", "/users/create", $"/users/{user.Id}/edit" })
                Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync(path)).StatusCode);
            foreach (var method in new[] { "POST", "PUT", "DELETE" })
            {
                var fields = Fields("blocked@example.com");
                fields["_method"] = method;
                Assert.Equal(HttpStatusCode.Forbidden, (await browser.Submit("/settings/profile", method == "POST" ? "/users" : $"/users/{user.Id}", fields)).StatusCode);
            }
        }
        await app.AssertDatabaseMissing("users", new { Email = "blocked@example.com" });
    }

    [Fact]
    public async Task Admin_can_create_edit_and_delete_users_with_validation_and_cleanup()
    {
        var (browser, admin) = await Login(Role.Admin);
        using (browser)
        {
            Assert.Contains("href=\"/users\"", await browser.GetStringAsync("/dashboard"));
            Assert.Contains("User accounts", await browser.GetStringAsync("/users"));
            var fields = Fields("managed@example.com");
            fields["Id"] = admin.Id.ToString();
            fields["Role"] = "owner";
            await browser.Submit("/users/create", "/users", fields);
            await app.AssertDatabaseMissing("users", new { Email = "managed@example.com" });
            fields["Role"] = "admin";
            fields["Password"] = fields["PasswordConfirmation"] = "";
            await browser.Submit("/users/create", "/users", fields);
            await app.AssertDatabaseMissing("users", new { Email = "managed@example.com" });
            fields["Password"] = fields["PasswordConfirmation"] = "password123";
            Assert.Equal("/users", (await browser.Submit("/users/create", "/users", fields)).Headers.Location?.OriginalString);
            var target = await app.Run(() => User.Where(u => u.Email == "managed@example.com").FirstOrFail());
            Assert.Equal(Role.Admin, target.Role);
            Assert.Null(target.EmailVerifiedAt);
            Assert.NotEqual("password123", target.Password);
            var edit = $"/users/{target.Id}/edit";
            var update = $"/users/{target.Id}";
            var html = await browser.GetStringAsync(edit);
            Assert.Contains("value=\"admin\" selected=\"selected\"", html);
            Assert.DoesNotContain(target.Password, html);
            fields["_method"] = "PUT";
            fields["Password"] = fields["PasswordConfirmation"] = "";
            fields["Name"] = "<script>bad()</script>";
            fields["Role"] = "user";
            Assert.Equal("/users", (await browser.Submit(edit, update, fields)).Headers.Location?.OriginalString);
            var changed = await app.Run(() => User.FindOrFail(target.Id));
            Assert.Equal(Role.User, changed.Role);
            Assert.Equal(target.Password, changed.Password);
            Assert.Contains("&lt;script&gt;", await browser.GetStringAsync(edit));
            fields["Email"] = admin.Email;
            await browser.Submit(edit, update, fields);
            Assert.Contains("This email is already registered.", await browser.GetStringAsync(edit));
            fields["Email"] = "changed-managed@example.com";
            fields["Password"] = fields["PasswordConfirmation"] = "changed-password";
            await app.Run(async () =>
            {
                var current = await User.FindOrFail(target.Id);
                current.EmailVerifiedAt = DateTime.UtcNow;
                await current.Save();
                await current.CreateToken("admin-test");
                await DB.Table("password_reset_tokens").Insert(new { Email = current.Email, Token = "old" });
            });
            Assert.Equal("/users", (await browser.Submit(edit, update, fields)).Headers.Location?.OriginalString);
            changed = await app.Run(() => User.FindOrFail(target.Id));
            Assert.Null(changed.EmailVerifiedAt);
            Assert.True(await app.Run(() => Task.FromResult(Hash.Check("changed-password", changed.Password))));
            await app.AssertDatabaseMissing("password_reset_tokens", new { Email = target.Email });
            Assert.Equal(0, await app.Run(async () => await (await User.FindOrFail(target.Id)).Tokens().Count()));
            await browser.Submit(edit, update, new() { ["_method"] = "DELETE", ["DeletePassword"] = "wrong" });
            Assert.NotNull(await app.Run(() => User.Find(target.Id)));
            await app.Run(async () =>
            {
                await (await User.FindOrFail(target.Id)).CreateToken("delete-test");
                await DB.Table("password_reset_tokens").Insert(new { Email = changed.Email, Token = "delete" });
            });
            Assert.Equal("/users", (await browser.Submit(edit, update, new() { ["_method"] = "DELETE", ["DeletePassword"] = "password" })).Headers.Location?.OriginalString);
            Assert.Null(await app.Run(() => User.Find(target.Id)));
            await app.AssertDatabaseMissing("password_reset_tokens", new { Email = changed.Email });
            Assert.Equal(0, await app.Run(() => target.Tokens().Count()));
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(edit)).StatusCode);
        }
    }

    [Fact]
    public async Task Admin_cannot_delete_or_demote_self_and_writes_require_csrf()
    {
        var (browser, admin) = await Login(Role.Admin);
        using (browser)
        {
            var edit = $"/users/{admin.Id}/edit";
            var fields = Fields(admin.Email);
            fields["_method"] = "PUT";
            fields["Id"] = "0";
            await browser.Submit(edit, $"/users/{admin.Id}", fields);
            Assert.Equal(Role.Admin, (await app.Run(() => User.FindOrFail(admin.Id))).Role);
            Assert.Equal(HttpStatusCode.Forbidden, (await browser.Submit(edit, $"/users/{admin.Id}", new() { ["_method"] = "DELETE", ["DeletePassword"] = "password" })).StatusCode);
            foreach (var method in new[] { "POST", "PUT", "DELETE" })
            {
                fields["_method"] = method;
                Assert.Equal(419, (int)(await browser.PostAsync(method == "POST" ? "/users" : $"/users/{admin.Id}", new FormUrlEncodedContent(fields))).StatusCode);
            }
            await app.Run(async () =>
            {
                var current = await User.FindOrFail(admin.Id);
                current.Role = Role.User;
                await current.Save();
            });
            Assert.Equal(HttpStatusCode.Forbidden, (await browser.GetAsync("/users")).StatusCode);
        }
    }

    [Fact]
    public async Task User_list_is_paginated()
    {
        var (browser, _) = await Login(Role.Admin);
        using (browser)
        {
            await app.Run(() => User.Factory().Count(16).CreateMany());
            var first = await browser.GetStringAsync("/users");
            Assert.Contains("Next", first);
            var second = await browser.GetStringAsync("/users?page=2");
            Assert.Contains("Previous", second);
            Assert.Contains("Page 2", second);
        }
    }
}
