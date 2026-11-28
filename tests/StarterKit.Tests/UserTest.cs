using System.Text.Json;
using StarterKit.Models;

namespace StarterKit.Tests;

public class UserTest
{
    [Theory]
    [InlineData("John Doe", "JD")]
    [InlineData("admin", "A")]
    [InlineData("John Michael Doe", "JM")]
    [InlineData("  john\t doe  ", "JD")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("éva smith", "ÉS")]
    [InlineData("😀 Tester", "😀T")]
    public void Initials_uses_the_first_two_name_parts(string name, string expected)
    {
        Assert.Equal(expected, new User { Name = name }.Initials);
    }

    [Fact]
    public void Initials_tracks_name_changes_and_is_appended_to_json()
    {
        var user = new User { Name = "John Doe", Password = "private" };
        Assert.Equal("JD", user.Initials);
        user.Name = "Ada Lovelace";
        Assert.Equal("AL", user.Initials);
        using var json = JsonDocument.Parse(user.ToJson());
        Assert.Equal("AL", json.RootElement.GetProperty("initials").GetString());
        Assert.False(json.RootElement.TryGetProperty("password", out _));
    }
}
