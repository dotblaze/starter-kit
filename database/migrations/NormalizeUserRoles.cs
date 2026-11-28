namespace StarterKit.Database.Migrations;

[Migration("2026_11_28_000001_normalize_user_roles")]
public class NormalizeUserRoles : Migration
{
    public override void Up() => DB.Statement(
        "UPDATE users SET role = CASE role WHEN 'Admin' THEN 'admin' WHEN 'User' THEN 'user' ELSE role END WHERE role IN ('Admin', 'User')")
        .GetAwaiter().GetResult();

    public override void Down() => DB.Statement(
        "UPDATE users SET role = CASE role WHEN 'admin' THEN 'Admin' WHEN 'user' THEN 'User' ELSE role END WHERE role IN ('admin', 'user')")
        .GetAwaiter().GetResult();
}
