using System.Threading.RateLimiting;
using MidnightCommit.Api.Common;
using MidnightCommit.Api.Features.Auth;
using MidnightCommit.Api.Features.Favorites;
using MidnightCommit.Api.Features.Games;
using MidnightCommit.Api.Infrastructure.Configuration;
using MidnightCommit.Api.Infrastructure.Igdb;
using Microsoft.EntityFrameworkCore;
using MidnightCommit.Api.Data;

// Il file .env va caricato PRIMA di creare il builder: il builder legge le variabili
// d'ambiente al momento della creazione. Le variabili già presenti nell'ambiente vincono.
var dotEnv = DotEnv.LoadIfPresent(Directory.GetCurrentDirectory(), AppContext.BaseDirectory);

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Servizi (Dependency Injection)
// ---------------------------------------------------------------------------

// Integrazione IGDB: opzioni validate all'avvio, client singleton, gateway.
builder.Services.AddIgdb(builder.Configuration);

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IGameCatalogService, GameCatalogService>();

// Errori uniformi in formato Problem Details (application/problem+json).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<IgdbExceptionHandler>();

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// CORS: necessario solo se il frontend chiama l'API da un'altra origine.
// In sviluppo il proxy di Angular rende le chiamate same-origin, quindi è una rete di sicurezza.
const string FrontendCors = "Frontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddPolicy(FrontendCors, policy =>
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().WithMethods("GET")));

// Rate limiting verso i NOSTRI client: protegge la quota IGDB (4 req/s per Client ID)
// da un singolo utente che martella l'API.
const string ApiRateLimit = "api";
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(ApiRateLimit, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// Login con Twitch (OAuth 2.0) + sessione in un cookie HttpOnly. Vedi Features/Auth/AuthSetup.cs.
builder.Services.AddAppAuthentication(builder.Configuration);

var app = builder.Build();

// Applica le migrazioni mancanti all'avvio, in ogni ambiente (anche nel container in Production):
// con una sola istanza del backend è il modo più semplice per tenere lo schema allineato al codice.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

if (dotEnv is not null)
{
    // Si registrano solo percorso e conteggi, mai i valori.
    app.Logger.LogInformation(
        "Configurazione caricata da {Path}: {Loaded} variabili impostate, {Skipped} già definite nell'ambiente.",
        dotEnv.Path, dotEnv.Loaded, dotEnv.SkippedExisting);
}

// ---------------------------------------------------------------------------
// Pipeline HTTP (l'ordine dei middleware conta)
// ---------------------------------------------------------------------------

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // http://localhost:5000/openapi/v1.json
}

app.UseCors(FrontendCors);
app.UseAuthentication();   // legge il cookie e gestisce /signin-twitch
app.UseAuthorization();    // applica RequireAuthorization() (401 se non collegato)
app.UseRateLimiter();

app.MapHealthChecks("/health");

app.MapGroup("/api/v1")
    .MapGamesEndpoints()
    .MapAuthEndpoints()
    .MapFavoritesEndpoints()
    .RequireRateLimiting(ApiRateLimit);

app.Run();

// Rende Program visibile ai test di integrazione (WebApplicationFactory<Program>).
public partial class Program;
