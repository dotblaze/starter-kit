namespace StarterKit.Exceptions;

/// <summary>Register application callbacks without replacing DotBlaze's exception handler.</summary>
public static class Handler
{
    public static void Register(WebApplication app)
    {
        DotBlaze.Exceptions.ShouldRenderJsonWhen((context, _) => WantsJson(context));

        DotBlaze.Exceptions.Report<AccountSuspendedException>(exception =>
        {
            // Internal details belong in logs, not in the browser response.
            app.Logger.LogWarning(exception, "Account access was suspended");
        }).Stop();

        DotBlaze.Exceptions.Render<AccountSuspendedException>((_, context) =>
        {
            if (WantsJson(context))
                return Results.Json(new { message = "Your account has been suspended." }, statusCode: 403);

            return DotBlaze.Exceptions.View("errors/account-suspended", status: 403);
        });
        // Register other exception types here; return null from a renderer to use native handling.
    }

    static bool WantsJson(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api") || context.Request.WantsJson();
}
