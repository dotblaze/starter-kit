using FluentValidation;
using StarterKit.Models;

namespace StarterKit.LiveComponents;

public class TodoList : LiveComponent<TodoList>
{
    public string Title { get; set; } = "";
    public string Filter { get; set; } = "all";
    public int Page { get; set; } = 1;
    public Paginator<Todo> Results { get; private set; } = null!;
    public int Remaining { get; private set; }

    long UserId => Auth.User<User>()?.Id ?? throw new AuthorizationException();

    public override Task Boot()
    {
        // Live actions are separate requests; never trust a user ID from component state.
        _ = UserId;
        return Task.CompletedTask;
    }

    public override void Rules(RuleSet<TodoList> r) =>
        r.Field(x => x.Title).NotEmpty().MaximumLength(255);

    public override async Task Rendering()
    {
        var userId = UserId;
        Filter = Filter is "active" or "completed" ? Filter : "all";
        Page = Math.Max(1, Page);
        var query = Todo.Where(t => t.UserId == userId);
        if (Filter != "all") query = query.Where(t => t.IsCompleted == (Filter == "completed"));
        Results = await query.OrderByDesc(t => t.Id).Paginate(10, Page);
        if (Page > Results.LastPage)
        {
            Page = Results.LastPage;
            Results = await query.OrderByDesc(t => t.Id).Paginate(10, Page);
        }
        Remaining = await Todo.Where(t => t.UserId == userId && !t.IsCompleted).Count();
    }

    public async Task Add()
    {
        Title = (Title ?? "").Trim();
        await Validate();
        await new Todo { UserId = UserId, Title = Title }.Save();
        Title = "";
        Filter = "all";
        Page = 1;
    }

    public async Task SetCompleted(long id, bool completed)
    {
        var userId = UserId;
        var todo = await Todo.Where(t => t.Id == id && t.UserId == userId).FirstOrFail();
        todo.IsCompleted = completed;
        await todo.Save();
    }

    public async Task Delete(long id)
    {
        var userId = UserId;
        var todo = await Todo.Where(t => t.Id == id && t.UserId == userId).FirstOrFail();
        await todo.Delete();
    }

    public void UpdatedFilter() => Page = 1;
    public void GoToPage(int page) => Page = Math.Max(1, page);
}
