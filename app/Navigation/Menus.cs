using StarterKit.Enums;
using StarterKit.Models;

namespace StarterKit.Navigation;

public static class Menus
{
    public static bool CanAccess(string route, User? user) =>
        user is not null && Values().FirstOrDefault(item => item.Route == route)?.Access(user) == true;

    public static MenuItem[] Values() =>
    [
        new(
            Title: "Dashboard",
            Route: "dashboard",
            Icon: "home",
            Access: user => user.Role is Role.Admin or Role.User,
            Active: (request, _) => request.RouteIs("dashboard")),
        new(
            Title: "ToDo List",
            Route: "todos.index",
            Icon: "check",
            Access: user => user.Role is Role.Admin or Role.User,
            Active: (request, _) => request.RouteIs("todos.*")),
        new(
            Title: "Users",
            Route: "users.index",
            Icon: "user",
            Access: user => user.Role == Role.Admin,
            Active: (request, _) => request.RouteIs("users.*")),
        new(
            Title: "Admin Panel",
            Route: "panel.admin.index",
            Icon: "home",
            Access: user => user.Role == Role.Admin,
            Active: (request, _) => request.RouteIs("panel.admin.*")),
    ];
}

// Access is shared with menu middleware; Active is only for visual highlighting.
public sealed record MenuItem(
    string Title,
    string Route,
    string Icon,
    Func<User, bool> Access,
    Func<HttpRequest, User, bool> Active);
