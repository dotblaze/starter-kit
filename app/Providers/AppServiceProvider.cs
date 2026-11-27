using BladeStarterKit.Middleware;

namespace BladeStarterKit.Providers;

public class AppServiceProvider : Provider
{
    public override void Register(IServiceCollection services, IConfiguration config)
    {
        // Register application services here.
    }

    public override void Boot(WebApplication app)
    {
        Route.AliasMiddleware<AddRequestId>("request-id");
    }
}
