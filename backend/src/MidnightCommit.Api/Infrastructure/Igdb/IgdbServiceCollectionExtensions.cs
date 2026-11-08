using IGDB;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace MidnightCommit.Api.Infrastructure.Igdb;

public static class IgdbServiceCollectionExtensions
{
    /// <summary>
    /// Registra l'integrazione IGDB nel container di Dependency Injection.
    /// Le opzioni sono validate all'avvio: se Client ID / Secret mancano l'applicazione
    /// non parte (fail fast) invece di fallire alla prima richiesta.
    /// </summary>
    public static IServiceCollection AddIgdb(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<IgdbOptions>()
            .Bind(configuration.GetSection(IgdbOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);

        // Singleton: un'unica istanza condivide token OAuth e limitatore di frequenza.
        // Istanze multiple supererebbero il limite di 4 richieste/secondo per Client ID.
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<IgdbOptions>>().Value;
            return IGDBClient.CreateWithDefaults(options.ClientId, options.ClientSecret);
        });

        services.AddSingleton<IIgdbGateway, IgdbGateway>();
        return services;
    }
}
