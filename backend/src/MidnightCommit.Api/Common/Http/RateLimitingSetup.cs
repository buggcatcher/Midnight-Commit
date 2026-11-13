using System.Threading.RateLimiting;

namespace MidnightCommit.Api.Common.Http;

/// <summary>
/// Rate limiting verso i NOSTRI client: protegge la quota IGDB (4 richieste al secondo per Client ID)
/// da un singolo utente che martella l'API.
/// </summary>
public static class RateLimitingSetup
{
    /// <summary>Nome della policy, da usare con <c>RequireRateLimiting(...)</c>.</summary>
    public const string ApiPolicy = "api";

    public const int PermitLimit = 120;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Finestra fissa di 120 richieste al minuto per indirizzo IP.
    /// Dietro nginx l'IP reale arriva da X-Forwarded-For: serve ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
    /// (impostata in docker-compose.yaml), altrimenti tutti gli utenti condividono l'IP di nginx.
    /// </summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(ApiPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = PermitLimit,
                        Window = Window,
                        QueueLimit = 0,
                    }));
        });
        return services;
    }
}
