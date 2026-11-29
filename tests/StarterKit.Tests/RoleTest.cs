using System.Net;
using DotBlaze;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StarterKit.Database.Seeders;
using StarterKit.Enums;
using StarterKit.Models;

namespace StarterKit.Tests;

[Collection("app")]
public class RoleTest(StarterApp app) : IClassFixture<StarterApp>
{
    [Fact]
    public async Task Public_registration_cannot_choose_admin_role()
    {
        using var browser = app.Browser();
        var fields = StarterApp.Registration("role-registration@example.com");
        fields["Role"] = "Admin";
        var response = await browser.Submit("/register", "/register", fields);
        Assert.Equal("/dashboard", response.Headers.Location?.OriginalString);
        var user = await app.Run(() => User.Where(u => u.Email == fields["Email"]).First());
        Assert.Equal(Role.User, user!.Role);
        await app.AssertDatabaseHas("users", new { Email = user.Email, Role = "user" });
        await app.Run(async () =>
        {
            var current = await User.FindOrFail(user.Id);
            current.Fill(new { Role = Role.Admin });
            await current.Save();
        });
        Assert.Equal(Role.User, (await app.Run(() => User.FindOrFail(user.Id))).Role);
    }

    [Fact]
    public async Task Sample_accounts_cast_roles_and_can_login_without_email_verification()
    {
        await Seed();
        foreach (var (email, role) in new[] { ("admin@example.com", Role.Admin), ("user@example.com", Role.User) })
        {
            var user = await app.Run(() => User.Where(u => u.Email == email).First());
            Assert.Equal(role, user!.Role);
            Assert.NotNull(user.EmailVerifiedAt);
            Assert.NotEqual("password", user.Password);
            Assert.True(await app.Run(() => Task.FromResult(Hash.Check("password", user.Password))));
            await app.AssertDatabaseHas("users", new { Email = email, Role = role.GetValue() });
            using var browser = app.Browser();
            var login = await browser.Submit("/login", "/login", new() { ["Email"] = email, ["Password"] = "password" });
            Assert.Equal("/dashboard", login.Headers.Location?.OriginalString);
            using var dashboard = await browser.GetAsync("/dashboard");
            Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
            var html = await dashboard.Content.ReadAsStringAsync();
            Assert.Contains($"class=\"role-badge\" data-color=\"{role.GetColor()}\"", html);
            Assert.Contains($"<span class=\"sr-only\">Role: </span>{role.GetLabel()}</span>", html);
        }

        await app.Run(async () =>
        {
            var admin = (await User.Where(u => u.Email == "admin@example.com").First())!;
            admin.Role = Role.User;
            admin.Password = "changed-password";
            admin.Name = "Existing account";
            await admin.Save();
        });
        await Seed();
        var existing = await app.Run(() => User.Where(u => u.Email == "admin@example.com").First());
        Assert.Equal(Role.User, existing!.Role);
        Assert.Equal("Existing account", existing.Name);
        Assert.True(await app.Run(() => Task.FromResult(Hash.Check("changed-password", existing.Password))));
        Assert.Equal(1, await app.Run(() => User.Where(u => u.Email == "admin@example.com").Count()));
        Assert.Equal(1, await app.Run(() => User.Where(u => u.Email == "user@example.com").Count()));
    }

    [Fact]
    public async Task Sample_seeder_rejects_production()
    {
        using var host = new HostBuilder().UseEnvironment("Production").Build();
        var environment = host.Services.GetRequiredService<IHostEnvironment>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new DatabaseSeeder(environment).Run());
    }

    [Fact]
    public async Task Role_migration_preserves_existing_users_and_can_be_reapplied()
    {
        await using var legacy = new StarterApp();
        await legacy.InitializeAsync();
        await legacy.Run(async () =>
        {
            await DB.Statement("UPDATE migrations SET batch = 2 WHERE migration IN ('2026_11_28_000000_add_role_to_users_table', '2026_11_28_000001_normalize_user_roles')");
            var migrator = ServiceScope.Current.GetRequiredService<Migrator>();
            Assert.Equal(2, (await migrator.Rollback()).Count);
            await DB.Statement("INSERT INTO users (name, email, password) VALUES ({0}, {1}, {2})",
                "Legacy User", "legacy@example.com", Hash.Make("legacy-password"));
            Assert.Equal(2, (await migrator.Migrate()).Count);
            Assert.Empty(await migrator.Migrate());
        });
        var user = await legacy.Run(() => User.Where(u => u.Email == "legacy@example.com").First());
        Assert.Equal("Legacy User", user!.Name);
        Assert.Equal(Role.User, user.Role);
        Assert.True(await legacy.Run(() => Task.FromResult(Hash.Check("legacy-password", user.Password))));
    }

    [Theory]
    [InlineData(Role.Admin, "admin", "Admin", "danger")]
    [InlineData(Role.User, "user", "User", "success")]
    public void Role_exposes_backing_value_label_and_color(Role role, string value, string label, string color)
    {
        Assert.Equal(value, role.GetValue());
        Assert.Equal(label, role.GetLabel());
        Assert.Equal(color, role.GetColor());
        Assert.Equal(role, RoleExtensions.FromValue(value));
        Assert.Equal(role, RoleExtensions.FromValue(label));
        Assert.Throws<ArgumentException>(() => RoleExtensions.FromValue("editor"));
        Assert.Throws<ArgumentOutOfRangeException>(() => ((Role)99).GetValue());
    }

    [Fact]
    public async Task Normalization_preserves_roles_and_supports_rollback()
    {
        await using var legacy = new StarterApp();
        await legacy.InitializeAsync();
        await legacy.Run(async () =>
        {
            await DB.Statement("INSERT INTO users (name, email, password, role) VALUES ('Admin', 'old-admin@example.com', 'unused', 'Admin'), ('User', 'old-user@example.com', 'unused', 'User')");
            var migration = new StarterKit.Database.Migrations.NormalizeUserRoles();
            migration.Up();
            migration.Up();
            Assert.Equal(Role.Admin, (await User.Where(u => u.Role == Role.Admin).First())!.Role);
            migration.Down();
        });
        await legacy.AssertDatabaseHas("users", new { Email = "old-admin@example.com", Role = "Admin" });
        await legacy.Run(() =>
        {
            new StarterKit.Database.Migrations.NormalizeUserRoles().Up();
            return Task.CompletedTask;
        });
        await legacy.AssertDatabaseHas("users", new { Email = "old-admin@example.com", Role = "admin" });
        await legacy.AssertDatabaseHas("users", new { Email = "old-user@example.com", Role = "user" });
    }

    Task Seed() => app.Run(() => new DatabaseSeeder(app.Services.GetRequiredService<IHostEnvironment>()).Run());
}
