namespace StarterKit.Database.Migrations;

[Migration("2026_11_28_000002_create_todos_table")]
public class CreateTodosTable : Migration
{
    public override void Up() => Schema.Create("todos", t =>
    {
        t.Id();
        t.ForeignId("user_id");
        t.String("title");
        t.Boolean("is_completed").Default(false);
        t.Timestamps();
        t.Index("user_id", "id");
    });

    public override void Down() => Schema.DropIfExists("todos");
}
