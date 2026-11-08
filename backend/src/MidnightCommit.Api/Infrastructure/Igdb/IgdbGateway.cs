using IGDB;
using Polly;
using RestEase;

namespace MidnightCommit.Api.Infrastructure.Igdb;

/// <summary>
/// Implementazione di <see cref="IIgdbGateway"/> basata su IGDB.NET.
///
/// Cosa fa già la libreria (IGDBClient.CreateWithDefaults):
/// - ottiene il token OAuth2 da https://id.twitch.tv/oauth2/token (client_credentials),
///   lo tiene in memoria e lo rinnova automaticamente su 401;
/// - aggiunge gli header Client-ID e "Authorization: Bearer ...";
/// - limita le richieste in uscita (≈4/s, max 6 concorrenti) tramite una policy Polly.
///
/// Cosa aggiungiamo qui:
/// - retry con attesa crescente se IGDB risponde comunque 429 Too Many Requests;
/// - traduzione di ogni errore tecnico in <see cref="IgdbUnavailableException"/>;
/// - logging della query fallita, per diagnosticare errori di sintassi APIcalypse.
/// </summary>
internal sealed class IgdbGateway(IGDBClient client, TimeProvider timeProvider, ILogger<IgdbGateway> logger)
    : IIgdbGateway
{
    private const string CountHeader = "X-Count";
    private const int TooManyRequests = 429;
    private const string TwitchAuthHost = "id.twitch.tv";

    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)];

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string endpoint, string query, CancellationToken cancellationToken)
    {
        var items = await ExecuteAsync(() => client.QueryAsync<T>(endpoint, query), endpoint, query, cancellationToken);
        return items ?? [];
    }

    public async Task<IgdbPage<T>> QueryWithCountAsync<T>(string endpoint, string query, CancellationToken cancellationToken)
    {
        // Response<T> di RestEase è IDisposable: rilascia l'HttpResponseMessage sottostante.
        using var response = await ExecuteAsync(
            () => client.QueryWithResponseAsync<T>(endpoint, query), endpoint, query, cancellationToken);

        int? total = null;
        if (response.ResponseMessage.Headers.TryGetValues(CountHeader, out var values)
            && int.TryParse(values.FirstOrDefault(), out var parsed))
        {
            total = parsed;
        }

        return new IgdbPage<T>(response.GetContent() ?? [], total);
    }

    private async Task<TResult> ExecuteAsync<TResult>(
        Func<Task<TResult>> operation, string endpoint, string query, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                // IGDBClient non accetta CancellationToken: WaitAsync smette di attendere
                // se il client HTTP del browser chiude la connessione.
                return await operation().WaitAsync(cancellationToken);
            }
            catch (ApiException ex) when ((int)ex.StatusCode == TooManyRequests && attempt < RetryDelays.Length)
            {
                logger.LogWarning("IGDB 429 su {Endpoint}: nuovo tentativo tra {Delay}.", endpoint, RetryDelays[attempt]);
                await Task.Delay(RetryDelays[attempt], timeProvider, cancellationToken);
            }
            catch (ApiException ex) when (ex.RequestUri?.Host == TwitchAuthHost)
            {
                // Il token OAuth viene chiesto a id.twitch.tv: un errore qui significa quasi
                // sempre Client ID / Client Secret errati o revocati.
                logger.LogError(ex, "Twitch ha rifiutato le credenziali ({Status}). Controlla Igdb__ClientId e Igdb__ClientSecret.", (int)ex.StatusCode);
                throw new IgdbUnavailableException(
                    $"Autenticazione Twitch fallita (stato {(int)ex.StatusCode}): controllare Igdb__ClientId e Igdb__ClientSecret.", ex);
            }
            catch (ApiException ex)
            {
                logger.LogError(ex, "IGDB ha risposto {Status} su {Endpoint}. Query: {Query}", (int)ex.StatusCode, endpoint, query);
                throw new IgdbUnavailableException($"IGDB ha risposto con stato {(int)ex.StatusCode}.", ex);
            }
            catch (ExecutionRejectedException ex)
            {
                // Sollevata dalla policy Polly della libreria quando la coda locale è piena.
                logger.LogWarning(ex, "Richiesta verso IGDB rifiutata dal limitatore locale ({Endpoint}).", endpoint);
                throw new IgdbUnavailableException("Troppe richieste verso IGDB, riprovare tra poco.", ex);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Timeout dell'HttpClient (non è il client del browser ad aver annullato).
                logger.LogError(ex, "Timeout nella chiamata a IGDB ({Endpoint}).", endpoint);
                throw new IgdbUnavailableException("IGDB non ha risposto in tempo.", ex);
            }
            catch (HttpRequestException ex)
            {
                logger.LogError(ex, "Errore di rete verso IGDB ({Endpoint}).", endpoint);
                throw new IgdbUnavailableException("IGDB non è raggiungibile.", ex);
            }
        }
    }
}
