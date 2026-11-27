using BladeStarterKit.Controllers;

namespace BladeStarterKit.Routes;

/// <summary>Web routes, registered by app/Providers/RouteServiceProvider.</summary>
public static class Web
{
    public static void Map()
    {
        Route.Get<HomeController>("/", c => c.Index).Name("home");
        Route.Get<DashboardController>("/dashboard", c => c.Index).Name("dashboard").Middleware("auth", "verified");
    }
}
