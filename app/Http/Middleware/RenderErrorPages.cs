namespace StarterKit.Middleware;

public class RenderErrorPages(IWebHostEnvironment environment, IConfiguration config, ILogger<RenderErrorPages> logger) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        // Run outside DotBlaze's pipeline to include errors from CSRF and maintenance middleware.
        app.Use(Invoke);
        next(app);
    };

    async Task Invoke(HttpContext context, RequestDelegate next)
    {
        if (!IsBrowserRequest(context.Request))
        {
            await next(context);
            return;
        }

        var original = context.Response.Body;
        using var body = new ErrorBody(original, () => ShouldRender(context));
        context.Response.Body = body;
        try
        {
            await next(context);
            await context.Response.BodyWriter.FlushAsync(context.RequestAborted);
        }
        finally
        {
            context.Response.Body = original;
        }

        if (context.Response.HasStarted || !ShouldRender(context)) return;

        var response = context.Response;
        var status = response.StatusCode;
        response.ContentLength = null;
        response.Headers.Remove("Content-Encoding");
        response.Headers.Remove("Content-Disposition");
        response.Headers.Remove("Content-Range");
        response.Headers.Remove("ETag");
        response.Headers.CacheControl = "no-store";
        response.Headers["X-Request-Id"] = context.TraceIdentifier;
        response.ContentType = "text/html; charset=utf-8";
        if (HttpMethods.IsHead(context.Request.Method)) return;

        string html;
        try
        {
            var view = status is 401 or 403 or 404 or 419 or 429 or 500 or 503 ? $"errors/{status}" : "errors/http";
            html = await context.RequestServices.GetRequiredService<IViewRenderer>()
                .Render(view, status);
        }
        catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(exception, "Could not render the error page for status {StatusCode}", status);
            response.ContentType = "text/plain; charset=utf-8";
            html = $"{status} | Request failed";
        }
        await response.WriteAsync(html, context.RequestAborted);
    }

    bool ShouldRender(HttpContext context)
    {
        var response = context.Response;
        if (response.HasStarted || response.StatusCode is < 400 or > 599) return false;
        if (response.StatusCode == 500 && (config.GetValue<bool?>("app:debug")
            ?? (environment.IsDevelopment() || environment.IsEnvironment("Testing")))) return false;

        return response.ContentType is null
            || response.ContentType.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase)
            || response.ContentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsBrowserRequest(HttpRequest request)
    {
        if (request.WantsJson() || request.Path.StartsWithSegments("/api")
            || request.Headers.ContainsKey("Upgrade") || HttpMethods.IsConnect(request.Method)) return false;
        var accept = request.Headers.Accept.ToString();
        return accept.Length == 0 || accept.Contains("text/html", StringComparison.OrdinalIgnoreCase) || accept.Contains("*/*");
    }

    // Discard only replaceable error bodies; successful responses and downloads stream normally.
    sealed class ErrorBody(Stream inner, Func<bool> discard) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => inner.Position = value; }
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
        public override void SetLength(long value) => inner.SetLength(value);
        public override void Flush() { if (!discard()) inner.Flush(); }
        public override Task FlushAsync(CancellationToken cancellationToken) =>
            discard() ? Task.CompletedTask : inner.FlushAsync(cancellationToken);
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (!discard()) inner.Write(buffer, offset, count);
        }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            discard() ? Task.CompletedTask : inner.WriteAsync(buffer, offset, count, cancellationToken);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            discard() ? ValueTask.CompletedTask : inner.WriteAsync(buffer, cancellationToken);
    }
}
