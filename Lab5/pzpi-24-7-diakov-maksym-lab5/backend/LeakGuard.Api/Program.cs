using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using LeakGuard.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string is missing.");

builder.Services.AddDbContext<LeakGuardDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<
    IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<TestAnalysisService>();
builder.Services.AddScoped<ReportService>();

builder.Services.AddHttpClient<GeminiReportService>(client =>
{
    client.BaseAddress = new Uri(
        "https://generativelanguage.googleapis.com/");

    client.Timeout = TimeSpan.FromSeconds(60);
});

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("JWT key is missing.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = "LeakGuard",
                ValidateAudience = true,
                ValidAudience = "LeakGuard.Clients",
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtKey)),
                ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 }
            };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var claim = context.Principal?
                    .FindFirstValue(ClaimTypes.NameIdentifier);

                if (!Guid.TryParse(claim, out var id))
                {
                    context.Fail("Invalid user ID.");
                    return;
                }

                var db = context.HttpContext.RequestServices
                    .GetRequiredService<LeakGuardDbContext>();

                var user = await db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.Id == id,
                        context.HttpContext.RequestAborted);

                var role = context.Principal?
                    .FindFirstValue(ClaimTypes.Role);

                if (user is null ||
                    !user.IsActive ||
                    user.Role.ToString() != role)
                {
                    context.Fail("User access has changed.");
                }
            }
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:ApplyMigrations"))
{
    using var scope = app.Services.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<LeakGuardDbContext>();

    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception ex) when (
        (ex as Npgsql.PostgresException ??
         ex.InnerException as Npgsql.PostgresException)
            ?.SqlState == Npgsql.PostgresErrorCodes.SerializationFailure)
    {
        if (context.Response.HasStarted)
            throw;

        context.Response.StatusCode = 409;

        await context.Response.WriteAsJsonAsync(new
        {
            message = "Concurrent operation. Retry the request."
        });
    }
});
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AuditMiddleware>();

app.MapControllers().RequireAuthorization();

app.MapGet("/api/health", () =>
    Results.Ok(new
    {
        status = "ok",
        service = "LeakGuard"
    })).AllowAnonymous();

app.MapGet("/api/health/db", async (
    LeakGuardDbContext db, CancellationToken ct) =>
{
    var connected = await db.Database.CanConnectAsync(ct);

    return connected
        ? Results.Ok(new { status = "connected" })
        : Results.StatusCode(503);
}).AllowAnonymous();

app.Run();






