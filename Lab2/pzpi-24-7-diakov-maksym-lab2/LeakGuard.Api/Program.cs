using System.Text.Json.Serialization;
using LeakGuard.Api.Data;
using Microsoft.EntityFrameworkCore;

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

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.MapGet("/api/health", () =>
    Results.Ok(new
    {
        status = "ok",
        service = "LeakGuard"
    }));

app.MapGet("/api/health/db", async (
    LeakGuardDbContext db,
    CancellationToken ct) =>
{
    var connected = await db.Database.CanConnectAsync(ct);

    return connected
        ? Results.Ok(new { status = "connected" })
        : Results.StatusCode(503);
});

app.Run();