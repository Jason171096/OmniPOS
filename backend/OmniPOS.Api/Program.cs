using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5432;Database=omnipos;Username=omnipos;Password=omnipos_dev_password";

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

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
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
        logger.LogWarning(ex, "Could not migrate/seed database on startup. Verify PostgreSQL connection string.");
    }
}

app.Run();

public partial class Program;
