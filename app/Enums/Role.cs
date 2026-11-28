namespace StarterKit.Enums;

public enum Role
{
    User = 0,
    Admin = 1,
}

public static class RoleExtensions
{
    public static string GetValue(this Role role) => role switch
    {
        Role.Admin => "admin",
        Role.User => "user",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role."),
    };

    public static Role FromValue(string value) => value switch
    {
        // Accept legacy values while existing installations transition to lowercase storage.
        "admin" or "Admin" => Role.Admin,
        "user" or "User" => Role.User,
        _ => throw new ArgumentException("Unknown role value.", nameof(value)),
    };

    public static string GetLabel(this Role role) => role switch
    {
        Role.Admin => "Admin",
        Role.User => "User",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role."),
    };

    public static string GetColor(this Role role) => role switch
    {
        Role.Admin => "danger",
        Role.User => "success",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role."),
    };
}
