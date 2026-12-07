using StarterKit.Casts;
using StarterKit.Enums;

namespace StarterKit.Models;

public class User : Model<User>, IAuthenticatable, INotifiable, ICanResetPassword, IMustVerifyEmail, IHasApiTokens, ITwoFactorAuthenticatable
{
    public long Id { get; set; }
    [Fillable] public string Name { get; set; } = "";
    [Fillable] public string Email { get; set; } = "";
    // Role is server-managed, never mass-assignable from registration or profile input.
    [Cast(typeof(RoleCast))] public Role Role { get; set; } = Role.User;
    public DateTime? EmailVerifiedAt { get; set; }
    [Fillable, Hidden, Cast(typeof(Hashed))] public string Password { get; set; } = "";
    [Hidden] public string? RememberToken { get; set; }
    [Hidden] public string? TwoFactorSecret { get; set; }
    [Hidden] public string? TwoFactorRecoveryCodes { get; set; }
    public DateTime? TwoFactorConfirmedAt { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<Post> Posts { get; set; } = [];

    /// <summary>Computed from the first two name parts; included in JSON, not stored in the database.</summary>
    [Appends] public string Initials => string.Concat(Name
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Take(2)
        .Select(word => System.Globalization.StringInfo.GetNextTextElement(word).ToUpperInvariant()));

    public Task DeleteAccount() => DB.Transaction(async () =>
    {
        await Todo.Where(t => t.UserId == Id).Delete();
        await Tag.Where(tag => tag.UserId == Id).Delete();
        await this.Tokens().Delete();
        await this.Notifications().Delete();
        await DB.Table("password_reset_tokens").Where("email", Email).Delete();
        await Delete();
    });
}
