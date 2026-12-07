using StarterKit.Controllers;

namespace StarterKit.Routes;

/// <summary>Web routes, registered by app/Providers/RouteServiceProvider.</summary>
public static class Web
{
    public static void Map()
    {
        Route.Get<HomeController>("/", c => c.Index).Name("home").Middleware("request-id");
        Route.Get<DashboardController>("/dashboard", c => c.Index).Name("dashboard").Middleware("auth", "verified", "menu:dashboard");
        Route.Get<TodoController>("/todos", c => c.Index).Name("todos.index").Middleware("auth", "menu:todos.index");
        Route.Middleware("auth", "verified", "menu:users.index").Group(() =>
        {
            Route.Get<UsersController>("/users", c => c.Index).Name("users.index");
            Route.Get<UsersController>("/users/create", c => c.Create).Name("users.create");
            Route.Post<UsersController>("/users", c => c.Store).Name("users.store");
            Route.Post<UsersController>("/users/{id:long}/notify", c => c.Notify).Name("users.notify").Middleware("throttle:10,1");
            Route.Get<UsersController>("/users/{id:long}/edit", c => c.Edit).Name("users.edit");
            Route.Put<UsersController>("/users/{id:long}", c => c.Update).Name("users.update");
            Route.Delete<UsersController>("/users/{id:long}", c => c.Destroy).Name("users.destroy").Middleware("throttle:6,1");
        });
        Route.Middleware("auth").Group(() =>
        {
            Route.Get<NotificationController>("/notifications", c => c.Index).Name("notifications.index");
            Route.Post<NotificationController>("/notifications/read", c => c.MarkAllRead).Name("notifications.read");
            Route.Get<SettingsController>("/settings/profile", c => c.Profile).Name("profile.edit");
            Route.Patch<SettingsController>("/settings/profile", c => c.UpdateProfile).Name("profile.update");
            Route.Delete<SettingsController>("/settings/profile", c => c.Destroy).Name("profile.destroy").Middleware("throttle:6,1");
            Route.Get<SettingsController>("/settings/password", c => c.Password).Name("password.edit");
            Route.Put<SettingsController>("/settings/password", c => c.UpdatePassword).Name("password.update").Middleware("throttle:6,1");
            Route.Get<SettingsController>("/settings/appearance", c => c.Appearance).Name("appearance.edit");
        });
    }
}
