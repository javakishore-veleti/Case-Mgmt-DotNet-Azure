using System.Diagnostics;

namespace CaseMgmt.Web.Services;

public sealed class ApiRequestLoggingHandler(ILogger<ApiRequestLoggingHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var method = request.Method.Method;
        var path = request.RequestUri is null
            ? "(unknown)"
            : request.RequestUri.PathAndQuery;
        logger.LogInformation("API call {Method} {Path} started", method, path);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            stopwatch.Stop();
            logger.LogInformation(
                "API call {Method} {Path} completed {StatusCode} in {ElapsedMilliseconds} ms",
                method,
                path,
                (int)response.StatusCode,
                stopwatch.ElapsedMilliseconds);
            return response;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();
            logger.LogError(
                exception,
                "API call {Method} {Path} failed after {ElapsedMilliseconds} ms",
                method,
                path,
                stopwatch.ElapsedMilliseconds);
            throw;
        }
    }
}
