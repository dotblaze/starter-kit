using AngleSharp.Html.Parser;
using DotBlaze;
using Microsoft.Extensions.DependencyInjection;

namespace StarterKit.Tests;

[Collection("app")]
public class IconTest(StarterApp app) : IClassFixture<StarterApp>
{
    [Theory]
    [InlineData("home")]
    [InlineData("folder")]
    [InlineData("book")]
    [InlineData("settings")]
    [InlineData("chevrons")]
    [InlineData("panel")]
    [InlineData("close")]
    [InlineData("logout")]
    [InlineData("user")]
    [InlineData("sun")]
    [InlineData("moon")]
    [InlineData("monitor")]
    [InlineData("arrow")]
    [InlineData("check")]
    public async Task Shared_icons_render_inline_SVG_from_the_package(string name)
    {
        var html = await app.Run(() => ServiceScope.Current.GetRequiredService<IViewRenderer>().Render("_Icon", name));
        var document = new HtmlParser().ParseDocument(html);
        var icon = Assert.Single(document.QuerySelectorAll("svg"));
        Assert.Contains("icon", icon.ClassList);
        Assert.Equal("0 0 24 24", icon.GetAttribute("viewBox"));
        Assert.Equal("true", icon.GetAttribute("aria-hidden"));
        Assert.Equal("false", icon.GetAttribute("focusable"));
        Assert.NotNull(icon.QuerySelector("path, circle, rect, line, polyline, polygon"));
        Assert.Null(icon.QuerySelector("use"));
        Assert.DoesNotContain("<x-lucide-", html);
    }
}
