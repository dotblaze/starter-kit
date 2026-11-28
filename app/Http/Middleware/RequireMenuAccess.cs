using StarterKit.Models;
using StarterKit.Navigation;

namespace StarterKit.Middleware;

public class RequireMenuAccess : IParameterizedRouteMiddleware
{
    public async Task Handle(HttpContext context, Func<Task> next, string[] parameters)
    {
        // Missing or unknown menu keys deny access, including on Live update requests.
        if (parameters.Length != 1 || !Menus.CanAccess(parameters[0], Auth.User<User>()))
            throw new AuthorizationException();
        await next();
    }
}
