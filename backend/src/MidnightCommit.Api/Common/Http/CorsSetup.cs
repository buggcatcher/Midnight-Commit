namespace MidnightCommit.Api.Common.Http;

/// <summary>
/// CORS: serve solo se il frontend chiama l'API da un'altra origine.
/// Con nginx (Docker) e con il proxy di Angular (ng serve) le chiamate sono same-origin,
/// quindi questa policy è una rete di sicurezza.
/// </summary>
public static class CorsSetup
{
    public const string FrontendPolicy = "Frontend";

    /// <summary>Origini ammesse da <c>Cors:AllowedOrigins</c> (appsettings.json), solo richieste GET.</summary>
    public static IServiceCollection AddFrontendCors(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
            options.AddPolicy(FrontendPolicy, policy =>
                policy.WithOrigins(allowedOrigins).AllowAnyHeader().WithMethods("GET")));
        return services;
    }
}
