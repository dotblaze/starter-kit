using StarterKit.Middleware;

namespace StarterKit.Providers;

public class AppServiceProvider : Provider
{
    public override void Register(IServiceCollection services, IConfiguration config)
    {
        services.AddTrustProxies(); // Configure KnownProxies / KnownIPNetworks for your reverse proxy.
        services.AddTrustHosts();   // Production requests must match the host in APP_URL.
    }
    public override void Boot(WebApplication app)
    {
        if (app.Environment.IsProduction())
        {
            URL.ForceScheme("https");
        }
        Route.AliasMiddleware<AddRequestId>("request-id");
        Route.AliasMiddleware<RequireMenuAccess>("menu");
        StarterKit.Exceptions.Handler.Register(app);
    }
}
