namespace MidnightCommit.Api.Features.Games;

/// <summary>Ordinamenti disponibili nel catalogo.</summary>
public enum CatalogSort
{
    /// <summary>Per numero di valutazioni ricevute (indicatore di notorietà).</summary>
    Popular,
    /// <summary>Per voto complessivo (utenti + critica), solo giochi con un minimo di voti.</summary>
    Rating,
    /// <summary>Per data di uscita, dal più recente (solo giochi già usciti).</summary>
    Newest,
    /// <summary>Alfabetico.</summary>
    Name,
}

/// <summary>
/// Parametri grezzi della query string di <c>GET /api/v1/games</c>, così come arrivano dal client.
/// Vengono validati e normalizzati in <see cref="CatalogQuery"/>.
/// </summary>
public sealed class CatalogRequest
{
    public string? Search { get; set; }
    public long? Genre { get; set; }
    public long? Platform { get; set; }
    public string? Sort { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

/// <summary>Richiesta di catalogo già validata: i servizi ricevono solo dati corretti.</summary>
public sealed record CatalogQuery(
    string? Search,
    long? GenreId,
    long? PlatformId,
    CatalogSort Sort,
    int Page,
    int PageSize)
{
    public const int DefaultPageSize = 24;
    public const int MaxPageSize = 50;
    public const int MaxPage = 10_000;
    public const int MaxSearchLength = 100;

    public int Offset => (Page - 1) * PageSize;

    /// <summary>
    /// Valida <paramref name="request"/>. In caso di errore restituisce false e un dizionario
    /// campo → messaggi, nel formato atteso da <c>Results.ValidationProblem</c> (RFC 9457).
    /// </summary>
    public static bool TryCreate(
        CatalogRequest request,
        out CatalogQuery query,
        out Dictionary<string, string[]> errors)
    {
        errors = [];

        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        if (search is { Length: > MaxSearchLength })
        {
            errors[nameof(request.Search)] = [$"La ricerca può contenere al massimo {MaxSearchLength} caratteri."];
        }

        if (request.Genre is <= 0)
        {
            errors[nameof(request.Genre)] = ["L'id del genere deve essere positivo."];
        }

        if (request.Platform is <= 0)
        {
            errors[nameof(request.Platform)] = ["L'id della piattaforma deve essere positivo."];
        }

        // Si accettano solo i NOMI degli ordinamenti: Enum.TryParse accetterebbe anche
        // numeri ("1") e combinazioni ("name,rating"), che non fanno parte del contratto.
        var sort = CatalogSort.Popular;
        if (!string.IsNullOrWhiteSpace(request.Sort) && !TryParseSort(request.Sort.Trim(), out sort))
        {
            errors[nameof(request.Sort)] =
                [$"Ordinamento non valido. Valori ammessi: {string.Join(", ", Enum.GetNames<CatalogSort>().Select(n => n.ToLowerInvariant()))}."];
        }

        var page = request.Page ?? 1;
        if (page is < 1 or > MaxPage)
        {
            errors[nameof(request.Page)] = [$"La pagina deve essere compresa tra 1 e {MaxPage}."];
        }

        var pageSize = request.PageSize ?? DefaultPageSize;
        if (pageSize is < 1 or > MaxPageSize)
        {
            errors[nameof(request.PageSize)] = [$"La dimensione della pagina deve essere compresa tra 1 e {MaxPageSize}."];
        }

        query = new CatalogQuery(search, request.Genre, request.Platform, sort, page, pageSize);
        return errors.Count == 0;
    }

    private static bool TryParseSort(string value, out CatalogSort sort)
    {
        foreach (var candidate in Enum.GetValues<CatalogSort>())
        {
            if (string.Equals(candidate.ToString(), value, StringComparison.OrdinalIgnoreCase))
            {
                sort = candidate;
                return true;
            }
        }
        sort = CatalogSort.Popular;
        return false;
    }
}
