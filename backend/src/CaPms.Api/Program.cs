using CaPms.Api.Middleware;
using CaPms.Application.DTOs.Common;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Auth;
using CaPms.Infrastructure.Data;
using CaPms.Infrastructure.Data.Seed;
using CaPms.Infrastructure.Hangfire;
using CaPms.Infrastructure.Interceptors;
using CaPms.Infrastructure.Services;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;

var webRoot = new[]
{
    Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"),
    Path.Combine(AppContext.BaseDirectory, "wwwroot"),
    Path.Combine(Directory.GetCurrentDirectory(), "src", "CaPms.Api", "wwwroot")
}.FirstOrDefault(Directory.Exists);

var builder = webRoot is not null
    ? WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = webRoot })
    : WebApplication.CreateBuilder(args);
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var isExportOpenApi = args.Contains("--export-openapi");
var isPrototypeMode = args.Contains("--prototype");
var isMemoryPrototype = args.Contains("--prototype-memory");
var allowHttp = isPrototypeMode
    || args.Contains("--allow-http")
    || string.Equals(Environment.GetEnvironmentVariable("CAPMS_ALLOW_HTTP"), "true", StringComparison.OrdinalIgnoreCase);

// ─── Serilog ───
builder.Host.UseSerilog((context, config) =>
    config.ReadFrom.Configuration(context.Configuration)
          .Enrich.FromLogContext()
          .WriteTo.Console());

// ─── Exception Handling ───
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// ─── Database (PostgreSQL via EF Core) ───
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditSaveChangesInterceptor>();

builder.Services.AddDbContext<AppDbContext>((sp, options) =>
{
    if (isMemoryPrototype)
    {
        options.UseInMemoryDatabase("CaPmsPrototype");
    }
    else if (isPrototypeMode)
    {
        var protoDbDir = Path.Combine(builder.Environment.ContentRootPath, "data");
        Directory.CreateDirectory(protoDbDir);
        var protoDbPath = Environment.GetEnvironmentVariable("CAPMS_PROTOTYPE_DB")
            ?? Path.Combine(protoDbDir, "capms_prototype_v2.db");
        options.UseSqlite($"Data Source={protoDbPath}");
        options.AddInterceptors(new SqlitePragmaInterceptor());
    }
    else
    {
        var rawConn = builder.Configuration.GetConnectionString("DefaultConnection")
            ?? Environment.GetEnvironmentVariable("DATABASE_URL");
        var connStr = NormalizePostgresConnectionString(rawConn);
        options.UseNpgsql(connStr, npgsql =>
        {
            npgsql.MigrationsAssembly("CaPms.Infrastructure");
            npgsql.EnableRetryOnFailure(3);
        });
    }
    options.AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>());
});

if (isPrototypeMode && !isMemoryPrototype)
{
    var keysDir = Path.Combine(builder.Environment.ContentRootPath, "data", "keys");
    Directory.CreateDirectory(keysDir);
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keysDir));
}
else if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CAPMS_KEYS_PATH")))
{
    var keysDir = Environment.GetEnvironmentVariable("CAPMS_KEYS_PATH")!;
    Directory.CreateDirectory(keysDir);
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(keysDir));
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
        | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// ─── Application & Infrastructure Services ───
builder.Services.AddScoped<IRbacService, RbacService>();
builder.Services.AddScoped<IClientExcelService, ClientExcelService>();
builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<IDocumentVaultService, DocumentVaultService>();
builder.Services.AddScoped<IPdfExportService, PdfExportService>();
builder.Services.AddScoped<TaskBackgroundJobs>();

// ─── ASP.NET Core Identity ───
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = isPrototypeMode ? 6 : 10;

    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// ─── Cookie Authentication ───
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = (builder.Environment.IsDevelopment() || allowHttp)
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    var sameSiteEnv = Environment.GetEnvironmentVariable("CAPMS_COOKIE_SAMESITE");
    options.Cookie.SameSite = sameSiteEnv?.ToLowerInvariant() switch
    {
        "none" => SameSiteMode.None,
        "strict" => SameSiteMode.Strict,
        _ => SameSiteMode.Lax
    };
    options.Cookie.Name = "CaPms.Auth";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);

    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

// ─── Hangfire (Background Jobs) ───
var skipHangfire = isExportOpenApi
    || isPrototypeMode
    || builder.Configuration.GetValue<bool>("DisableHangfire")
    || string.Equals(Environment.GetEnvironmentVariable("CAPMS_DISABLE_HANGFIRE"), "true", StringComparison.OrdinalIgnoreCase);
if (!skipHangfire)
{
    var hfConn = NormalizePostgresConnectionString(
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? Environment.GetEnvironmentVariable("DATABASE_URL"));
    builder.Services.AddHangfire(config =>
        config.UsePostgreSqlStorage(opts =>
            opts.UseNpgsqlConnection(hfConn)));
    builder.Services.AddHangfireServer();
}

// ─── Controllers & OpenAPI ───
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Info.Title = "CA Firm Practice Management System API";
        document.Info.Version = "v1";
        document.Info.Description = "REST API contract for Indian CA-PMS (.NET 10 LTS)";
        return Task.CompletedTask;
    });
});

// ─── CORS ───
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var configuredOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        var envOrigins = (Environment.GetEnvironmentVariable("CAPMS_CORS_ORIGINS") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var origins = configuredOrigins.Concat(envOrigins)
            .Select(o => o.Trim().TrimEnd('/'))
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (origins.Length > 0)
        {
            policy.WithOrigins(origins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        }
    });
});

var app = builder.Build();

// ─── Middleware Pipeline ───
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
    await next();
});

if (app.Environment.IsDevelopment() || isExportOpenApi)
{
    app.MapOpenApi();
}

// ─── Export OpenAPI Contract Mode ───
if (isExportOpenApi)
{
    var outputPath = args.SkipWhile(a => a != "--export-openapi").Skip(1).FirstOrDefault()
        ?? Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "..", "..", "contracts", "openapi.json"));
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

    await app.StartAsync();
    var addr = app.Urls.FirstOrDefault() ?? "http://127.0.0.1:5099";
    using var client = new HttpClient();
    var json = await client.GetStringAsync($"{addr}/openapi/v1.json");
    await File.WriteAllTextAsync(outputPath, json);
    await app.StopAsync();
    return;
}

if (!app.Environment.IsDevelopment() && !allowHttp)
{
    app.UseHttpsRedirection();
}
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

if (!skipHangfire)
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = app.Environment.IsDevelopment()
            ? []
            : [new HangfireAuthorizationFilter()]
    });

    RecurringJob.AddOrUpdate<TaskBackgroundJobs>(
        "generate-recurring-tasks",
        job => job.RunRecurringTaskGenerationAsync(),
        "0 1 * * *"); // Daily 06:30 IST (01:00 UTC)

    RecurringJob.AddOrUpdate<TaskBackgroundJobs>(
        "escalate-overdue-tasks",
        job => job.RunDeadlineEscalationAsync(),
        "30 2 * * *"); // Daily 08:00 IST (02:30 UTC)
}

app.MapControllers();

// ─── Optional Static SPA Fallback (Production Bundle) ───
var hasSpaRoot = !string.IsNullOrEmpty(app.Environment.WebRootPath) && Directory.Exists(app.Environment.WebRootPath);
if (hasSpaRoot)
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

// ─── Health Check Endpoint ───
app.MapGet("/api/v1/health", async (AppDbContext db) =>
{
    try
    {
        await db.Database.CanConnectAsync();
        return Results.Ok(new HealthResponse("healthy", DateTime.UtcNow, "connected", "1.0.0"));
    }
    catch (Exception ex)
    {
        return Results.Json(new HealthResponse("unhealthy", DateTime.UtcNow, "disconnected", "1.0.0", ex.Message), statusCode: 503);
    }
}).Produces<HealthResponse>(200).Produces<HealthResponse>(503);

if (hasSpaRoot)
{
    app.MapFallbackToFile("index.html");
}
else
{
    app.MapGet("/", () => Results.Ok(new
    {
        service = "CA Firm Practice Management System API",
        status = "running",
        health = "/api/v1/health",
        version = "1.0.0"
    }));
}

// ─── Optional Schema Init & Seed (Prototype / Development / Render Initial Boot) ───
var autoInitDb = string.Equals(Environment.GetEnvironmentVariable("CAPMS_AUTO_INIT_DB"), "true", StringComparison.OrdinalIgnoreCase)
    || builder.Configuration.GetValue<bool>("AutoInitDatabase");
var seedOnStartup = builder.Configuration.GetValue<bool>("SeedOnStartup")
    || string.Equals(Environment.GetEnvironmentVariable("SeedOnStartup"), "true", StringComparison.OrdinalIgnoreCase);
var seedDemo = isPrototypeMode || isMemoryPrototype
    || string.Equals(Environment.GetEnvironmentVariable("CAPMS_SEED_DEMO"), "true", StringComparison.OrdinalIgnoreCase);

if (isPrototypeMode || isMemoryPrototype || autoInitDb || (app.Environment.IsDevelopment() && seedOnStartup))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (isPrototypeMode && !isMemoryPrototype)
    {
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=10000;");
    }
    else if (autoInitDb)
    {
        if (db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync();
        else if (db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true)
            await SeedData.EnsureNpgsqlTablesCreatedAsync(db);
        else
            await db.Database.EnsureCreatedAsync();
    }

    if (isPrototypeMode || isMemoryPrototype || seedOnStartup)
    {
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var rm = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        await SeedData.InitializeAsync(db, um, rm, seedDemo);
    }
}

app.Run();

static string NormalizePostgresConnectionString(string? raw)
{
    if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
    if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        && !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        return raw;

    var uri = new Uri(raw);
    var userInfo = uri.UserInfo.Split(':', 2);
    var port = uri.Port > 0 ? uri.Port : 5432;
    var csb = new Npgsql.NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = port,
        Database = uri.AbsolutePath.TrimStart('/'),
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
        SslMode = Npgsql.SslMode.Require
    };
    return csb.ConnectionString;
}

public class HangfireAuthorizationFilter : Hangfire.Dashboard.IDashboardAuthorizationFilter
{
    public bool Authorize(Hangfire.Dashboard.DashboardContext context)
    {
        var httpContext = (context as Hangfire.Dashboard.AspNetCoreDashboardContext)?.HttpContext;
        return httpContext?.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole("SuperAdmin");
    }
}

public partial class Program { }
