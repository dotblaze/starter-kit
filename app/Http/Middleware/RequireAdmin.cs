using StarterKit.Enums;
using StarterKit.Models;

namespace StarterKit.Middleware;

public class RequireAdmin : IRouteMiddleware
{
    public async Task Handle(HttpContext context, Func<Task> next)
    {
        if (Auth.User<User>()?.Role != Role.Admin) throw new AuthorizationException();
        await next();
    }
}
