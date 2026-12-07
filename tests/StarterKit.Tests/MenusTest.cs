using System.Text.RegularExpressions;
using DotBlaze;
using StarterKit.Enums;
using StarterKit.Models;
using StarterKit.Navigation;

namespace StarterKit.Tests;

[Collection("app")]
public class MenusTest(StarterApp app) : IClassFixture<StarterApp>
{
    [Theory]
    [InlineData(Role.Admin, 4)]
    [InlineData(Role.User, 2)]
    public void Menu_access_is_centralized(Role role, int count)
    {
        var items = Menus.Values().Where(item => item.Access(new User { Role = role })).ToArray();
        Assert.Equal(count, items.Length);
        Assert.Equal(new[] { "Dashboard", "ToDo List" }, items.Take(2).Select(item => item.Title));
        Assert.Equal(role == Role.Admin, items.Any(item => item.Route == "users.index"));
    }

    [Theory]
    [InlineData(Role.Admin)]
    [InlineData(Role.User)]
    public async Task Admin_panel_protects_account_statistics(Role role)
    {
        var user = await app.Run(() => User.Factory().State(u => u.Role = role).Create());
        var page = await app.Client().ActingAs(user).Get("/admin");
        if (role == Role.Admin)
        {
            page.AssertOk();
            Assert.Contains("Registered accounts", page.Body);
        }
        else page.AssertStatus(403);
    }

    [Fact]
    public async Task Admin_sidebar_leads_to_working_sample_pages()
    {
        var admin = await app.Run(() => User.Factory().State(u => u.Role = Role.Admin).Create());
        var client = app.Client().ActingAs(admin);
        var dashboard = await client.Get("/admin");
        foreach (var slug in new[] { "posts", "reports", "products", "product-gallery", "supplier-catalog",
            "form-showcase", "schema-demos", "schema-wizards", "showcase-tasks" })
        {
            var path = $"/admin/{slug}";
            Assert.Contains($"href=\"{path}\"", dashboard.Body);
            (await client.Get(path)).AssertOk();
        }
        (await client.Get("/notifications")).AssertOk();
        var member = await app.Run(() => User.Factory().Create());
        (await app.Client().ActingAs(member).Get("/admin/posts/create")).AssertStatus(403);
    }

    [Fact]
    public void Unknown_menus_and_unauthenticated_users_are_denied()
    {
        Assert.False(Menus.CanAccess("users.index", null));
        Assert.False(Menus.CanAccess("unknown", new User { Role = Role.Admin }));
        foreach (var role in new[] { Role.Admin, Role.User })
        {
            var user = new User { Role = role };
            foreach (var item in Menus.Values())
                Assert.Equal(item.Access(user), Menus.CanAccess(item.Route, user));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("users.index,dashboard")]
    public async Task Middleware_rejects_missing_unknown_or_multiple_menu_keys(string keys)
    {
        var parameters = keys.Length == 0 ? Array.Empty<string>() : keys.Split(',');
        var called = false;
        await Assert.ThrowsAsync<AuthorizationException>(() => app.Run(() =>
            new StarterKit.Middleware.RequireMenuAccess().Handle(new Microsoft.AspNetCore.Http.DefaultHttpContext(),
                () => { called = true; return Task.CompletedTask; }, parameters)));
        Assert.False(called);
    }

    [Theory]
    [InlineData(Role.User, "/dashboard", "/dashboard", "Dashboard")]
    [InlineData(Role.User, "/todos", "/todos", "ToDo List")]
    [InlineData(Role.Admin, "/users", "/users", "Users")]
    [InlineData(Role.Admin, "/users/create", "/users", "Users")]
    [InlineData(Role.User, "/settings/profile", null, "Settings")]
    public async Task Layout_uses_menu_access_and_named_route_matching(Role role, string path, string? activeHref, string heading)
    {
        var user = await app.Run(() => User.Factory().State(u => u.Role = role).Create());
        var client = app.Client().ActingAs(user);
        var page = await client.Get(path);
        page.AssertOk();
        var navigation = Regex.Match(page.Body, "<nav aria-label=\"Platform\"[\\s\\S]*?</nav>").Value;
        var active = Regex.Matches(navigation, "<a href=\"([^\"]+)\"[^>]*aria-current=\"page\"");
        if (activeHref is null) Assert.Empty(active);
        else Assert.Equal(activeHref, Assert.Single(active).Groups[1].Value);
        Assert.Equal(role == Role.Admin, navigation.Contains("href=\"/users\""));
        Assert.Contains($"<span class=\"text-muted\">{heading}</span>", page.Body);
    }
}
