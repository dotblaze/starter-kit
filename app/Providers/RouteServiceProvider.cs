using BladeStarterKit.Routes;

namespace BladeStarterKit.Providers;

public class RouteServiceProvider : Provider
{
    public override void Boot(WebApplication app)
    {
        Web.Map();
        AuthRoutes.Map();
        Api.Map();
        ConsoleRoutes.Map();
        Channels.Map();
    }
}
