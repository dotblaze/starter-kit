using BladeStarterKit.Middleware;

namespace BladeStarterKit.Providers;

public class AppServiceProvider : Provider
{
    public override void Register(IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<IStartupFilter, RenderErrorPages>();
    }

    public override void Boot(WebApplication app)
    {
        Route.AliasMiddleware<AddRequestId>("request-id");
    }
}
