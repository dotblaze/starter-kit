namespace StarterKit.Database.Migrations;

[Migration("2026_11_28_000000_add_role_to_users_table")]
public class AddRoleToUsersTable : Migration
{
    public override void Up() => Schema.Table("users", t => t.String("role").Default("user"));

    // SQLite's EF migration generator rejects DropColumn without a target model; native SQL supports it.
    public override void Down() => DB.Statement("ALTER TABLE users DROP COLUMN role").GetAwaiter().GetResult();
}
