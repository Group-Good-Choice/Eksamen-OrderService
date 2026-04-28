using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using NLog;
using NLog.Web;
using OrderServiceAPI.Messaging;
using OrderServiceAPI.Repositories;
using Scalar.AspNetCore;

var logger = NLog.LogManager.Setup().LoadConfigurationFromAppSettings()
    .GetCurrentClassLogger();
logger.Debug("start order service");

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ── JWT authentication ────────────────────────────────────────────────
    var jwtSecret = Environment.GetEnvironmentVariable("Secret")
                    ?? builder.Configuration["Secret"]
                    ?? "dev-fallback-secret-change-me";
    var jwtIssuer = Environment.GetEnvironmentVariable("Issuer")
                    ?? builder.Configuration["Issuer"]
                    ?? "gc-auth";

    builder.Services
        .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtIssuer,
                ValidAudience = "http://localhost",
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtSecret))
            };
        });

    builder.Services.AddAuthorization();

    // ── HTTP clients for upstream services ────────────────────────────────
    var catalogBaseUrl = Environment.GetEnvironmentVariable("CATALOG_SERVICE_URL")
                         ?? builder.Configuration["CATALOG_SERVICE_URL"]
                         ?? "http://catalogservice:8080";
    var userBaseUrl = Environment.GetEnvironmentVariable("USER_SERVICE_URL")
                      ?? builder.Configuration["USER_SERVICE_URL"]
                      ?? "http://userservice:8080";

    builder.Services.AddHttpClient("CatalogService", c =>
        c.BaseAddress = new Uri(catalogBaseUrl));
    builder.Services.AddHttpClient("UserService", c =>
        c.BaseAddress = new Uri(userBaseUrl));

    // ── Core services ─────────────────────────────────────────────────────
    builder.Services.AddControllers();
    builder.Services.AddMemoryCache();
    builder.Services.AddOpenApi();
    builder.Services.AddSingleton<IOrderRepository, OrderRepository>();
    builder.Services.AddHostedService<RabbitMQConsumer>();

    // ── Logging ───────────────────────────────────────────────────────────
    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    var app = builder.Build();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference();
    }

    app.UseHttpsRedirection();
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();
    app.Run();
}
catch (Exception ex)
{
    logger.Error(ex, "Stopped program because of exception");
    throw;
}
finally
{
    NLog.LogManager.Shutdown();
}
