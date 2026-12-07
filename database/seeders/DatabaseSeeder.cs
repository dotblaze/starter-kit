using StarterKit.Enums;
using StarterKit.Models;

namespace StarterKit.Database.Seeders;

/// <summary>Sample accounts for local development: run `dotnet run -- db:seed` in Development.</summary>
public class DatabaseSeeder(IHostEnvironment environment) : Seeder
{
    public override async Task Run()
    {
        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            throw new InvalidOperationException("Sample accounts may only be seeded in Development or Testing.");

        await DB.Transaction(async () =>
        {
            await CreateSample("Admin", "admin@example.com", Role.Admin);
            await CreateSample("User", "user@example.com", Role.User);
            var admin = await User.Where(u => u.Email == "admin@example.com").FirstOrFail();
            if (admin.Role == Role.Admin)
            {
                if (!await Post.Where(p => p.UserId == admin.Id).Exists())
                    await Post.Factory().For(admin).CreateMany(12);
                await CatalogProductSeeder.Seed(admin.Id);
            }
        });
    }

    static async Task CreateSample(string name, string email, Role role)
    {
        // Re-running the seeder must not reset passwords or promote an existing account.
        if (await User.Where(u => u.Email == email).Exists()) return;

        await new User
        {
            Name = name,
            Email = email,
            Password = "password",
            Role = role,
            EmailVerifiedAt = DateTime.UtcNow,
        }.Save();
    }
}
