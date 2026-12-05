using System.Text.Json;
using System.Text.Json.Serialization;
using CaseMgmt.Api.Data;
using CaseMgmt.Api.Logging;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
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

builder.Services.AddProblemDetails();
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    });
builder.Services.AddOpenApi();

var databaseProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var connectionString = builder.Configuration.GetConnectionString("CaseDb");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'CaseDb' is not configured. Set ConnectionStrings__CaseDb.");
}

builder.Services.AddDbContext<CaseDbContext>(options =>
{
    if (databaseProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(connectionString);
        return;
    }

    if (!databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            $"Database provider '{databaseProvider}' is not supported. Use Sqlite or SqlServer.");
    }

    var sqlite = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
    if (!Path.IsPathRooted(sqlite.DataSource))
    {
        sqlite.DataSource = Path.Combine(builder.Environment.ContentRootPath, sqlite.DataSource);
    }

    var directory = Path.GetDirectoryName(sqlite.DataSource);
    if (!string.IsNullOrEmpty(directory))
    {
        Directory.CreateDirectory(directory);
    }

    options.UseSqlite(sqlite.ToString());
});

builder.Services.AddSingleton<DatabaseHealthCheck>();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()?
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray() ?? [];

if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("WebClients", policy =>
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
    });
}

var app = builder.Build();
var startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("CaseMgmt.Api.Startup");
startupLogger.LogInformation(
    "CaseMgmt.Api starting. Environment: {Environment}. Database provider: {DatabaseProvider}. CORS origins: {OriginCount}",
    app.Environment.EnvironmentName,
    databaseProvider,
    allowedOrigins.Length);

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CaseDbContext>();
    startupLogger.LogInformation("Preparing the case database.");
    await db.Database.EnsureCreatedAsync();
    if (app.Environment.IsDevelopment())
    {
        startupLogger.LogInformation("Seeding sample cases for Development.");
        await CaseDbSeeder.SeedAsync(db);
    }

    startupLogger.LogInformation("Case database is ready.");
}

app.Lifetime.ApplicationStarted.Register(() =>
{
    var urls = app.Urls.Count == 0 ? "assigned by the host" : string.Join(", ", app.Urls);
    startupLogger.LogInformation("CaseMgmt.Api started. Listening on {Urls}", urls);
});
app.Lifetime.ApplicationStopping.Register(() =>
{
    startupLogger.LogInformation("CaseMgmt.Api is stopping.");
});

app.UseForwardedHeaders();
app.UseMiddleware<RequestLoggingMiddleware>();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Beta"))
{
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler();
}

app.UseHttpsRedirection();

if (allowedOrigins.Length > 0)
{
    app.UseCors("WebClients");
}

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
