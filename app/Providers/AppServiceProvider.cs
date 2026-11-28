using StarterKit.Middleware;

namespace StarterKit.Providers;

public class AppServiceProvider : Provider
{
    public override void Register(IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<IStartupFilter, RenderErrorPages>();
    }

    public override void Boot(WebApplication app)
    {
        Route.AliasMiddleware<AddRequestId>("request-id");
        Route.AliasMiddleware<RequireAdmin>("admin");
        Exceptions.ShouldRenderJsonWhen((context, _) =>
            context.Request.Path.StartsWithSegments("/api") || context.Request.WantsJson());
    }
}
