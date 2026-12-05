using System.Diagnostics;

namespace CaseMgmt.Api.Logging;

public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "/";
        logger.LogInformation("HTTP {Method} {Path} started", method, path);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await next(context);
            stopwatch.Stop();
            logger.LogInformation(
                "HTTP {Method} {Path} completed {StatusCode} in {ElapsedMilliseconds} ms",
                method,
                path,
                context.Response.StatusCode,
                stopwatch.ElapsedMilliseconds);
        }
        catch (Exception exception)
        {
            stopwatch.Stop();
            logger.LogError(
                exception,
                "HTTP {Method} {Path} failed after {ElapsedMilliseconds} ms",
                method,
                path,
                stopwatch.ElapsedMilliseconds);
            throw;
        }
    }
}
