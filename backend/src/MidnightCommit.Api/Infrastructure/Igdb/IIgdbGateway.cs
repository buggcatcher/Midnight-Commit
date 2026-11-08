namespace MidnightCommit.Api.Infrastructure.Igdb;

/// <summary>
/// Porta d'accesso (gateway) verso IGDB. Il resto dell'applicazione dipende da questa
/// interfaccia e non dalla libreria esterna: così la libreria è sostituibile e i servizi
/// sono testabili con un'implementazione fittizia (vedi i test).
/// </summary>
public interface IIgdbGateway
{
    /// <summary>Esegue una query APIcalypse su un endpoint IGDB.</summary>
    Task<IReadOnlyList<T>> QueryAsync<T>(string endpoint, string query, CancellationToken cancellationToken);

    /// <summary>
    /// Come <see cref="QueryAsync{T}"/>, ma restituisce anche il numero totale di risultati
    /// (header <c>X-Count</c>), utile per la paginazione senza una seconda richiesta.
    /// </summary>
    Task<IgdbPage<T>> QueryWithCountAsync<T>(string endpoint, string query, CancellationToken cancellationToken);
}

/// <param name="Items">Elementi della pagina richiesta.</param>
/// <param name="TotalCount">Totale dei risultati che soddisfano la query, se IGDB lo comunica.</param>
public sealed record IgdbPage<T>(IReadOnlyList<T> Items, int? TotalCount);
