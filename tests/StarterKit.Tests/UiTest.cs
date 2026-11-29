using AngleSharp.Html.Parser;
using StarterKit.Models;

namespace StarterKit.Tests;

[Collection("app")]
public class UiTest(StarterApp app) : IClassFixture<StarterApp>
{
    [Theory]
    [InlineData("/", "Let's get started")]
    [InlineData("/login", "Log in")]
    [InlineData("/register", "Register")]
    public async Task Public_pages_show_headings_and_icons_on_primary_actions(string path, string heading)
    {
        using var browser = app.Browser();
        var html = await browser.GetStringAsync(path);
        var document = new HtmlParser().ParseDocument(html);
        var title = Assert.Single(document.QuerySelectorAll("h1"));
        Assert.Equal(heading, title.TextContent.Trim());
        Assert.DoesNotContain("sr-only", title.ClassList);
        var actions = document.QuerySelectorAll("main .ui-button-primary");
        Assert.NotEmpty(actions);
        foreach (var action in actions)
        {
            Assert.NotNull(action.QuerySelector("svg[aria-hidden=true]"));
            Assert.False(string.IsNullOrWhiteSpace(action.TextContent));
        }
        Assert.DoesNotContain("<x-lucide-", html);
        Assert.DoesNotContain("<x-ui.", html);
        if (path == "/")
        {
            Assert.Equal(3, document.QuerySelectorAll("[aria-label='Color theme'] button[aria-label]").Length);
            Assert.NotNull(document.QuerySelector("main a[href='/register']"));
        }
        else
        {
            Assert.NotNull(document.QuerySelector($"form[action='{path}'] input[name=__RequestVerificationToken]"));
            Assert.NotNull(document.QuerySelector("input[type=password][required]"));
        }
    }

    [Fact]
    public async Task Login_uses_UI_controls_without_losing_form_semantics()
    {
        using var browser = app.Browser();
        var html = await browser.GetStringAsync("/login");
        var document = new HtmlParser().ParseDocument(html);
        var email = document.QuerySelector("input#Email")!;
        Assert.Contains("ui-control", email.ClassList);
        Assert.Equal("email", email.GetAttribute("type"));
        Assert.Equal("Email", email.GetAttribute("name"));
        Assert.True(email.HasAttribute("required"));
        Assert.Equal("Email-error", email.GetAttribute("aria-describedby"));
        Assert.Equal("false", email.GetAttribute("aria-invalid"));
        Assert.Equal("password", document.QuerySelector("input#Password")!.GetAttribute("type"));
        Assert.NotNull(document.QuerySelector("input.ui-checkbox[name=Remember][type=checkbox][value=true]"));
        Assert.NotNull(document.QuerySelector("button.ui-button-primary[type=submit]"));
        Assert.NotNull(document.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.DoesNotContain("<x-ui.", html);
    }

    [Fact]
    public async Task User_actions_render_icons_alongside_accessible_labels()
    {
        var admin = await app.Run(() => User.Factory().State(user => user.Role = StarterKit.Enums.Role.Admin).Create());
        var page = await app.Client().ActingAs(admin).Get("/users");
        page.AssertOk();
        var document = new HtmlParser().ParseDocument(page.Body);
        foreach (var selector in new[] { "a[href='/users/create']", "a[aria-label^='Edit ']", "button[aria-label^='Notify ']" })
        {
            var actions = document.QuerySelectorAll(selector);
            Assert.NotEmpty(actions);
            foreach (var action in actions)
            {
                Assert.NotNull(action.QuerySelector("svg.icon[aria-hidden=true]"));
                Assert.False(string.IsNullOrWhiteSpace(action.TextContent));
            }
        }
        Assert.NotNull(document.QuerySelector("button [data-notify-label]"));
        Assert.DoesNotContain("<x-lucide-", page.Body);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task User_form_groups_fields_and_preserves_create_and_edit_semantics(bool editing)
    {
        var admin = await app.Run(() => User.Factory().State(user => user.Role = StarterKit.Enums.Role.Admin).Create());
        var target = await app.Run(() => User.Factory().Create());
        var page = await app.Client().ActingAs(admin).Get(editing ? $"/users/{target.Id}/edit" : "/users/create");
        page.AssertOk();
        var document = new HtmlParser().ParseDocument(page.Body);
        var account = document.QuerySelector("fieldset[aria-labelledby=account-heading]")!;
        Assert.NotNull(account.QuerySelector("input#Name"));
        Assert.NotNull(account.QuerySelector("input#Email"));
        Assert.NotNull(account.QuerySelector("select#Role"));
        var security = document.QuerySelector("fieldset[aria-labelledby=security-heading]")!;
        foreach (var id in new[] { "Password", "PasswordConfirmation" })
        {
            var password = security.QuerySelector($"input#{id}")!;
            Assert.Equal(!editing, password.HasAttribute("required"));
            Assert.Equal("password", password.GetAttribute("type"));
            Assert.True(string.IsNullOrEmpty(password.GetAttribute("value")));
        }
        var form = account.Closest("form")!;
        Assert.Equal(editing ? $"/users/{target.Id}" : "/users", form.GetAttribute("action"));
        Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
        Assert.Equal(editing, form.QuerySelector("input[name=_method][value=PUT]") is not null);
        var submit = form.QuerySelector("button[type=submit]")!;
        Assert.Contains(editing ? "Save changes" : "Create user", submit.TextContent);
        Assert.NotNull(submit.QuerySelector("svg[aria-hidden=true]"));
        Assert.NotNull(form.QuerySelector("a[href='/users'] svg"));
        Assert.Equal(editing, document.QuerySelector("dialog input[name=DeletePassword]") is not null);
        Assert.DoesNotContain("<x-lucide-", page.Body);
    }

    [Fact]
    public async Task Todo_UI_controls_preserve_Live_bindings_and_button_actions()
    {
        var user = await app.Run(() => User.Factory().Create());
        var page = await app.Client().ActingAs(user).Get("/todos");
        page.AssertOk();
        var document = new HtmlParser().ParseDocument(page.Body);
        var title = document.QuerySelector("input#todo-title")!;
        Assert.Contains("ui-control", title.ClassList);
        Assert.Equal("Title", title.GetAttribute("live:model"));
        Assert.True(title.HasAttribute("required"));
        var filter = document.QuerySelector("select#todo-filter")!;
        Assert.Contains("ui-control", filter.ClassList);
        Assert.Equal("Filter", filter.GetAttribute("live:model.live"));
        Assert.Equal(3, filter.QuerySelectorAll("option").Length);
        var add = document.QuerySelector("button.ui-button-primary[type=submit]")!;
        Assert.Equal("disabled", add.GetAttribute("live:loading.attr"));
        Assert.NotNull(add.QuerySelector("svg.icon[aria-hidden=true]"));
        Assert.DoesNotContain("<x-lucide-", page.Body);
        Assert.DoesNotContain("<x-ui.", page.Body);
    }
}
