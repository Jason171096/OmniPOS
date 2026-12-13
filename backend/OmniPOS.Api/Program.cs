using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Npgsql;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var portValue = builder.Configuration["PORT"] ?? Environment.GetEnvironmentVariable("PORT");
if (int.TryParse(portValue, out var port) && port > 0)
{
    builder.WebHost.UseUrls($"http://+:{port}");
}
else
{
    var configuredUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
    if (!string.IsNullOrWhiteSpace(configuredUrls) &&
        configuredUrls.Contains("${PORT", StringComparison.Ordinal))
    {
        builder.WebHost.UseUrls("http://+:8080");
    }
}

var connectionString = ResolveConnectionString(
    builder.Configuration,
    Environment.GetEnvironmentVariable("DATABASE_URL"));

builder.Services.AddDbContext<OmniPosDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<SaleService>();
builder.Services.AddScoped<CashRegisterService>();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Required so Swashbuckle displays enum string values accurately in OpenAPI schemas
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var allowedOrigins = ResolveAllowedOrigins(
    builder.Configuration,
    Environment.GetEnvironmentVariable("FRONTEND_URL"));

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        if (allowedOrigins.Length == 1 && allowedOrigins[0] == "*")
        {
            policy.AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "OmniPOS Multi-Store API",
        Version = "v1",
        Description = "API de Punto de Venta, Inventario Multisucursal (xmin), Caja y Analítica para Tienda 1 - Centro y Tienda 2 - Norte."
    });

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});

var app = builder.Build();

app.UseOmniPosExceptionHandler();
app.UseCors("FrontendPolicy");

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "OmniPOS API v1");
    options.RoutePrefix = "swagger";
});

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "OmniPOS.Api",
    timestamp = DateTimeOffset.UtcNow
})).WithTags("System");

app.MapOmniPosEndpoints();

var autoMigrate = app.Configuration.GetValue("Database:AutoMigrateAndSeed", true);
if (autoMigrate)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("StartupMigration");
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<OmniPosDbContext>();
        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync();
        }
        await DbSeeder.SeedAsync(db);
        logger.LogInformation("OmniPOS database migrated and seeded successfully.");
    }
    catch (Exception ex)
    {
        if (app.Environment.IsDevelopment())
        {
            logger.LogWarning(ex, "Could not migrate/seed database on startup. Verify PostgreSQL connection string.");
        }
        else
        {
            logger.LogError(ex, "Database migration/seed failed on startup.");
        }
    }
}

app.Run();

public partial class Program
{
    /// <summary>
    /// Resolves the PostgreSQL connection string giving priority to Railway's DATABASE_URL
    /// and falling back to ConnectionStrings:DefaultConnection for local development.
    /// </summary>
    public static string ResolveConnectionString(IConfiguration configuration, string? databaseUrlOverride = null)
    {
        var databaseUrl = !string.IsNullOrWhiteSpace(databaseUrlOverride)
            ? databaseUrlOverride
            : configuration["DATABASE_URL"];

        if (!string.IsNullOrWhiteSpace(databaseUrl))
        {
            return ConvertDatabaseUrlIfNeeded(databaseUrl.Trim());
        }

        var configuredConnection = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(configuredConnection))
        {
            return ConvertDatabaseUrlIfNeeded(configuredConnection.Trim());
        }

        return "Host=localhost;Port=5432;Database=omnipos;Username=omnipos;Password=omnipos_dev_password";
    }

    /// <summary>
    /// Converts a PostgreSQL URI (postgresql:// or postgres://) into an Npgsql key-value connection string.
    /// </summary>
    public static string ConvertDatabaseUrlIfNeeded(string rawConnection)
    {
        if (!rawConnection.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !rawConnection.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return rawConnection;
        }

        if (!Uri.TryCreate(rawConnection, UriKind.Absolute, out var uri) || string.IsNullOrWhiteSpace(uri.Host))
        {
            throw new InvalidOperationException("La variable DATABASE_URL no tiene un formato URI PostgreSQL válido.");
        }

        var userInfoParts = uri.UserInfo.Split(':', 2);
        var username = userInfoParts.Length > 0 ? Uri.UnescapeDataString(userInfoParts[0]) : string.Empty;
        var password = userInfoParts.Length > 1 ? Uri.UnescapeDataString(userInfoParts[1]) : string.Empty;
        var database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        var port = uri.Port > 0 ? uri.Port : 5432;

        var csb = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = port,
            Database = database,
            Username = username,
            Password = password,
            SslMode = SslMode.Require
        };

        return $"{csb.ConnectionString};Trust Server Certificate=true";
    }

    /// <summary>
    /// Resolves allowed CORS origins from FRONTEND_URL (comma-separated) with fallback to Cors:AllowedOrigins and localhost.
    /// </summary>
    public static string[] ResolveAllowedOrigins(IConfiguration configuration, string? frontendUrlOverride = null)
    {
        var frontendUrl = !string.IsNullOrWhiteSpace(frontendUrlOverride)
            ? frontendUrlOverride
            : configuration["FRONTEND_URL"];

        if (!string.IsNullOrWhiteSpace(frontendUrl))
        {
            var origins = frontendUrl
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(origin => origin.TrimEnd('/'))
                .Where(origin => !string.IsNullOrWhiteSpace(origin))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (origins.Length > 0)
            {
                return origins;
            }
        }

        var configuredOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (configuredOrigins is { Length: > 0 })
        {
            var normalized = configuredOrigins
                .Select(origin => origin.Trim().TrimEnd('/'))
                .Where(origin => !string.IsNullOrWhiteSpace(origin))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (normalized.Length > 0)
            {
                return normalized;
            }
        }

        return ["http://localhost:5173", "http://127.0.0.1:5173"];
    }
}
