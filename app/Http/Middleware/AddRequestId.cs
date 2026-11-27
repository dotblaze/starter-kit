namespace BladeStarterKit.Middleware;

public class AddRequestId : IRouteMiddleware
{
    public async Task Handle(HttpContext context, Func<Task> next)
    {
        context.Response.Headers["X-Request-Id"] = context.TraceIdentifier;
        await next();
    }
}
