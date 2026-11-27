using BladeStarterKit.Controllers;

namespace BladeStarterKit.Routes;

/// <summary>Web routes, registered by app/Providers/RouteServiceProvider.</summary>
public static class Web
{
    public static void Map()
    {
        Route.Get<HomeController>("/", c => c.Index).Name("home").Middleware("request-id");
        Route.Get<DashboardController>("/dashboard", c => c.Index).Name("dashboard").Middleware("auth", "verified");
        Route.Middleware("auth").Group(() =>
        {
            Route.Get<SettingsController>("/settings/profile", c => c.Profile).Name("profile.edit");
            Route.Patch<SettingsController>("/settings/profile", c => c.UpdateProfile).Name("profile.update");
            Route.Delete<SettingsController>("/settings/profile", c => c.Destroy).Name("profile.destroy").Middleware("throttle:6,1");
            Route.Get<SettingsController>("/settings/password", c => c.Password).Name("password.edit");
            Route.Put<SettingsController>("/settings/password", c => c.UpdatePassword).Name("password.update").Middleware("throttle:6,1");
            Route.Get<SettingsController>("/settings/appearance", c => c.Appearance).Name("appearance.edit");
        });
    }
}
