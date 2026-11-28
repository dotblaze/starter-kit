using StarterKit.Middleware;

namespace StarterKit.Providers;

public class AppServiceProvider : Provider
{
    public override void Boot(WebApplication app)
    {
        Route.AliasMiddleware<AddRequestId>("request-id");
        Route.AliasMiddleware<RequireAdmin>("admin");
        StarterKit.Exceptions.Handler.Register(app);
    }
}
