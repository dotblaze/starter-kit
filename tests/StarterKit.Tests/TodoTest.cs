using System.Net;
using System.Net.Http.Json;
using DotBlaze;
using StarterKit.Enums;
using StarterKit.Models;

namespace StarterKit.Tests;

[Collection("app")]
public class TodoTest(StarterApp app) : IClassFixture<StarterApp>
{
    [Theory]
    [InlineData(Role.User)]
    [InlineData(Role.Admin)]
    public async Task Tasks_are_interactive_validated_and_persist_across_visits(Role role)
    {
        var user = await app.Run(() => User.Factory().State(u => u.Role = role).Create());
        var client = app.Client().ActingAs(user);
        var live = await client.Live("/todos", "todo-list");
        await live.Call("Add");
        live.AssertHasErrors("Title");
        await live.Set(new { Title = new string('a', 256) });
        await live.Call("Add");
        live.AssertHasErrors("Title");
        await live.Set(new { Title = "  <script>example</script>  " });
        await live.Call("Add");
        live.AssertHasNoErrors().AssertSet("Title", "").AssertSee("<script>example</script>");
        Assert.DoesNotContain("<script>example</script>", live.Html);
        var todo = await app.Run(() => Todo.Where(t => t.UserId == user.Id).FirstOrFail());
        Assert.Equal("<script>example</script>", todo.Title);
        await live.Call("SetCompleted", todo.Id, true);
        Assert.True((await app.Run(() => Todo.FindOrFail(todo.Id))).IsCompleted);
        await live.Set(new { Filter = "active" });
        live.AssertDontSee(todo.Title);
        await live.Set(new { Filter = "completed" });
        live.AssertSee(todo.Title);
        var revisited = await client.Live("/todos", "todo-list");
        await revisited.Set(new { Filter = "completed" });
        revisited.AssertSee(todo.Title);
        await revisited.Call("SetCompleted", todo.Id, false);
        Assert.False((await app.Run(() => Todo.FindOrFail(todo.Id))).IsCompleted);
        await revisited.Call("Delete", todo.Id);
        Assert.Null(await app.Run(() => Todo.Find(todo.Id)));
    }

    [Fact]
    public async Task Tasks_are_private_and_live_updates_require_login_and_csrf()
    {
        var owner = await app.Run(() => User.Factory().Create());
        var other = await app.Run(() => User.Factory().Create());
        var todo = new Todo { UserId = owner.Id, Title = "Private task" };
        await app.Run(todo.Save);
        using var guest = app.Browser();
        Assert.Equal("/login", (await guest.GetAsync("/todos")).Headers.Location?.OriginalString);
        var client = app.Client().ActingAs(other);
        var live = await client.Live("/todos", "todo-list");
        await live.Set(new { Filter = "all" });
        live.AssertDontSee("Private task");
        await live.Call("SetCompleted", todo.Id, true);
        live.AssertStatus(404);
        await live.Call("Delete", todo.Id);
        live.AssertStatus(404);
        Assert.False((await app.Run(() => Todo.FindOrFail(todo.Id))).IsCompleted);
        var noToken = await client.Http.PostAsJsonAsync("/_live/update", new
        {
            snapshot = live.Snapshot, checksum = live.Checksum,
            calls = new[] { new { method = "Add" } },
        });
        Assert.Equal(419, (int)noToken.StatusCode);
        await client.Http.Submit("/settings/profile", "/logout", []);
        await live.Send(new { Title = "After logout" }, ("Add", []));
        if (live.Status == 200) live.AssertRedirect("/login");
        else Assert.Contains(live.Status, new[] { 401, 403, 419 });
        await app.AssertDatabaseMissing("todos", new { Title = "After logout" });
    }

    [Fact]
    public async Task Pagination_filter_reset_and_account_cleanup_work()
    {
        var owner = await app.Run(() => User.Factory().Create());
        var other = await app.Run(() => User.Factory().Create());
        await app.Run(async () =>
        {
            for (var i = 0; i < 11; i++)
                await new Todo { UserId = owner.Id, Title = $"Task {i}" }.Save();
            await new Todo { UserId = other.Id, Title = "Keep me" }.Save();
        });
        var live = await app.Client().ActingAs(owner).Live("/todos", "todo-list");
        await live.Call("GoToPage", 2);
        live.AssertSet("Page", 2).AssertSee("Task 0").AssertDontSee("Task 10");
        var last = await app.Run(() => Todo.Where(t => t.UserId == owner.Id && t.Title == "Task 0").FirstOrFail());
        await live.Call("Delete", last.Id);
        live.AssertSet("Page", 1);
        await live.Set(new { Filter = "completed" });
        live.AssertSet("Page", 1).AssertSee("No tasks in this filter.");
        await app.Run(owner.DeleteAccount);
        await app.AssertDatabaseMissing("todos", new { user_id = owner.Id });
        await app.AssertDatabaseHas("todos", new { user_id = other.Id, Title = "Keep me" });
    }
}
