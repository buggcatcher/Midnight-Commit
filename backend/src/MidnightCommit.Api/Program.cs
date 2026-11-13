using MidnightCommit.Api.Common.Errors;
using MidnightCommit.Api.Common.Http;
using MidnightCommit.Api.Features.Auth;
using MidnightCommit.Api.Features.Favorites;
using MidnightCommit.Api.Features.Games;
using MidnightCommit.Api.Infrastructure.Configuration;
using MidnightCommit.Api.Infrastructure.Data;
using MidnightCommit.Api.Infrastructure.Igdb;

// Program.cs è l'indice dell'applicazione: elenca COSA viene configurato.
// Il COME di ogni parte sta nel metodo Add… corrispondente (F12 nell'editor per aprirlo).

// Il file .env va caricato PRIMA di creare il builder: il builder legge le variabili
// d'ambiente al momento della creazione. Le variabili già presenti nell'ambiente vincono.
var dotEnv = DotEnv.LoadIfPresent(Directory.GetCurrentDirectory(), AppContext.BaseDirectory);

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Servizi (Dependency Injection)
// ---------------------------------------------------------------------------

builder.Services.AddIgdb(builder.Configuration);                   // Infrastructure/Igdb
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IGameCatalogService, GameCatalogService>();

builder.Services.AddDatabase(builder.Configuration);               // Infrastructure/Data/DatabaseSetup.cs
builder.Services.AddAppAuthentication(builder.Configuration);      // Features/Auth/AuthSetup.cs

builder.Services.AddErrorHandling();                               // Common/Errors/ErrorHandlingSetup.cs
builder.Services.AddFrontendCors(builder.Configuration);           // Common/Http/CorsSetup.cs
builder.Services.AddApiRateLimiting();                             // Common/Http/RateLimitingSetup.cs

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.MigrateDatabase();

if (dotEnv is not null)
{
    // Si registrano solo percorso e conteggi, mai i valori.
    app.Logger.LogInformation(
        "Configurazione caricata da {Path}: {Loaded} variabili impostate, {Skipped} già definite nell'ambiente.",
        dotEnv.Path, dotEnv.Loaded, dotEnv.SkippedExisting);
}

// ---------------------------------------------------------------------------
// Pipeline HTTP. Resta qui, tutta insieme, perché L'ORDINE CONTA:
// ogni richiesta attraversa i middleware dall'alto verso il basso.
// ---------------------------------------------------------------------------

app.UseExceptionHandler();      // 1. per primo: cattura le eccezioni di tutto ciò che segue
app.UseStatusCodePages();       // 2. dà un corpo Problem Details anche a 404/405 senza corpo

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();           // /openapi/v1.json, solo in sviluppo
}

app.UseCors(CorsSetup.FrontendPolicy);
app.UseAuthentication();        // 3. legge il cookie (chi sei) e gestisce /signin-twitch
app.UseAuthorization();         // 4. dopo l'autenticazione: applica RequireAuthorization() (401)
app.UseRateLimiter();           // 5. limita le richieste prima che arrivino agli endpoint

app.MapHealthChecks("/health");

app.MapGroup("/api/v1")
    .MapGamesEndpoints()
    .MapAuthEndpoints()
    .MapFavoritesEndpoints()
    .RequireRateLimiting(RateLimitingSetup.ApiPolicy);

app.Run();

// Rende Program visibile ai test di integrazione (WebApplicationFactory<Program>).
public partial class Program;
