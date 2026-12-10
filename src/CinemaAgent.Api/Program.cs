using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using CinemaAgent.Api;
using CinemaAgent.Storage;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Npgsql;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")
        ?? throw new InvalidOperationException("ConnectionStrings:Redis is missing")));
builder.Services.AddSingleton<ICinemaStore>(sp =>
    new RedisCinemaStore(sp.GetRequiredService<IConnectionMultiplexer>()));

builder.Services.AddSingleton(NpgsqlDataSource.Create(
    builder.Configuration.GetConnectionString("Db")
        ?? throw new InvalidOperationException("ConnectionStrings:Db is missing")));
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken();
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Tworzy brakujące tabele przy starcie
await Accounts.InitDbAsync(app.Services.GetRequiredService<NpgsqlDataSource>());

// Klucz API chroni dane kinowe; konta i grupy używają tokenu użytkownika
var expectedKey = Encoding.UTF8.GetBytes(builder.Configuration["Api:Key"] ?? "");
string[] withoutKey = ["/health", "/auth", "/me", "/groups"];
app.Use(async (ctx, next) =>
{
    if (withoutKey.Any(p => ctx.Request.Path.StartsWithSegments(p))) { await next(); return; }

    var provided = Encoding.UTF8.GetBytes(ctx.Request.Headers["X-Api-Key"].ToString());
    if (expectedKey.Length == 0 || provided.Length != expectedKey.Length ||
        !CryptographicOperations.FixedTimeEquals(provided, expectedKey))
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }
    await next();
});

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapAccounts();

app.MapGet("/health", () => Results.Ok());

app.MapGet("/schedule-keys", async (ICinemaStore store, CancellationToken ct) =>
    Results.Ok(await store.ScheduleKeysAsync(ct)));

app.MapGet("/movie-keys", async (ICinemaStore store, CancellationToken ct) =>
    Results.Ok(await store.MovieKeysAsync(ct)));

// POST because the key list can be too long for a query string
app.MapPost("/documents", async (ReadRequest req, ICinemaStore store, CancellationToken ct) =>
    Results.Ok(await store.ReadJsonAsync(req.Keys, ct)));

app.Run();

record ReadRequest(string[] Keys);