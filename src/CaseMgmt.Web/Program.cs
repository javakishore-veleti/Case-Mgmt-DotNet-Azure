using CaseMgmt.Web.Components;
using CaseMgmt.Web.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.AzureAppServices;

var builder = WebApplication.CreateBuilder(args);

if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME")))
{
    builder.Logging.AddAzureWebAppDiagnostics();
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var apiBaseUrl = builder.Configuration["Api:BaseUrl"];
if (string.IsNullOrWhiteSpace(apiBaseUrl))
{
    throw new InvalidOperationException(
        "Api:BaseUrl is not configured. Set Api__BaseUrl to the CaseMgmt.Api address.");
}

builder.Services.AddTransient<ApiRequestLoggingHandler>();
builder.Services.AddHttpClient<CaseApiClient>(client =>
{
    client.BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/");
})
.AddHttpMessageHandler<ApiRequestLoggingHandler>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();
var startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("CaseMgmt.Web.Startup");
startupLogger.LogInformation(
    "CaseMgmt.Web starting. Environment: {Environment}. Case API base URL: {ApiBaseUrl}",
    app.Environment.EnvironmentName,
    apiBaseUrl);
app.Lifetime.ApplicationStarted.Register(() =>
{
    var urls = app.Urls.Count == 0 ? "assigned by the host" : string.Join(", ", app.Urls);
    startupLogger.LogInformation("CaseMgmt.Web started. Listening on {Urls}", urls);
});
app.Lifetime.ApplicationStopping.Register(() =>
{
    startupLogger.LogInformation("CaseMgmt.Web is stopping.");
});

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
