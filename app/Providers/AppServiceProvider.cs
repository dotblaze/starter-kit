using StarterKit.Middleware;

namespace StarterKit.Providers;

public class AppServiceProvider : Provider
{
    public override void Boot(WebApplication app)
    {
        Route.AliasMiddleware<AddRequestId>("request-id");
        Route.AliasMiddleware<RequireMenuAccess>("menu");
        StarterKit.Exceptions.Handler.Register(app);
    }
}
