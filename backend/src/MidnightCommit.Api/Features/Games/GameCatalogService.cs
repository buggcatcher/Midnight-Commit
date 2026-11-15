using System.Globalization;
using MidnightCommit.Api.Infrastructure.Igdb;
using IGDB;
using IGDB.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace MidnightCommit.Api.Features.Games;

/// <summary>Casi d'uso del catalogo giochi (logica applicativa, indipendente da HTTP).</summary>
public interface IGameCatalogService
{
    Task<PagedResult<GameSummaryDto>> SearchAsync(CatalogQuery query, CancellationToken cancellationToken);

    Task<IReadOnlyList<GameSummaryDto>> GetListAsync(GameList list, int limit, CancellationToken cancellationToken);

    Task<GameDetailDto?> GetByIdAsync(long id, CancellationToken cancellationToken);

    /// <summary>
    /// Schede compatte di giochi scelti per id (per esempio i preferiti), nello stesso ordine
    /// degli id ricevuti. Gli id inesistenti su IGDB vengono saltati.
    /// </summary>
    Task<IReadOnlyList<GameSummaryDto>> GetSummariesAsync(IReadOnlyList<long> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Un gioco a caso fra TUTTI i giochi principali con copertina (sezione "Random" della home),
    /// diverso da <paramref name="excludeId"/> se possibile. Null se IGDB non restituisce nessun gioco.
    /// </summary>
    Task<GameDetailDto?> GetRandomAsync(long? excludeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<LookupDto>> GetGenresAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<LookupDto>> GetPlatformsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Implementazione basata su IGDB, con cache in memoria.
/// La cache è essenziale con un limite di 4 richieste/secondo: la home dello store
/// viene servita a tutti gli utenti dalla stessa copia per alcuni minuti.
/// </summary>
internal sealed class GameCatalogService(
    IIgdbGateway igdb,
    IMemoryCache cache,
    IOptions<IgdbOptions> options,
    TimeProvider timeProvider) : IGameCatalogService
{
    private static readonly TimeSpan CatalogTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ListTtl = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan DetailTtl = TimeSpan.FromHours(1);
    private static readonly TimeSpan LookupTtl = TimeSpan.FromHours(24);

    private const int MinVotesForRating = 20;
    private const int MinVotesForTopRated = 200;
    private const int NewReleasesWindowDays = 90;

    /// <summary>
    /// Quali giochi può estrarre "I'm feeling lucky", oltre ai giochi principali:
    /// solo quelli con una copertina, così la sezione ha sempre un'immagine da mostrare.
    /// </summary>
    internal const string RandomFilter = "cover != null";

    public Task<PagedResult<GameSummaryDto>> SearchAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        var igdbQuery = new IgdbQuery()
            .Fields(GameFields.Summary)
            .Where(GameFields.MainGamesOnly)
            .Limit(query.PageSize)
            .Offset(query.Offset);

        if (query.Search is not null)
        {
            igdbQuery.Search(query.Search); // ordinamento per rilevanza
        }
        else
        {
            ApplySort(igdbQuery, query.Sort);
        }

        if (query.GenreId is { } genreId)
        {
            igdbQuery.Where($"genres = ({Num(genreId)})");
        }
        if (query.PlatformId is { } platformId)
        {
            igdbQuery.Where($"platforms = ({Num(platformId)})");
        }

        var apicalypse = igdbQuery.Build();
        return GetOrCreateAsync($"catalog:{apicalypse}", CatalogTtl, async () =>
        {
            var page = await igdb.QueryWithCountAsync<Game>(IGDBClient.Endpoints.Games, apicalypse, cancellationToken);
            int? totalPages = page.TotalCount is { } total
                ? (int)Math.Ceiling(total / (double)query.PageSize)
                : null;

            return new PagedResult<GameSummaryDto>(
                page.Items.Select(GameMapper.ToSummary).ToArray(),
                query.Page,
                query.PageSize,
                page.TotalCount,
                totalPages);
        });
    }

    public Task<IReadOnlyList<GameSummaryDto>> GetListAsync(GameList list, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, GameListRoute.MaxLimit);

        return GetOrCreateAsync($"list:{list}:{limit}", ListTtl, () => list switch
        {
            GameList.Popular => GetPopularAsync(limit, cancellationToken),
            _ => QueryGamesAsync(BuildListQuery(list, limit), cancellationToken),
        });
    }

    public Task<GameDetailDto?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        var query = new IgdbQuery()
            .Fields(GameFields.Detail)
            .Where($"id = {Num(id)}")
            .Limit(1)
            .Build();

        return GetOrCreateAsync($"game:{id}", DetailTtl, async () =>
        {
            var games = await igdb.QueryAsync<Game>(IGDBClient.Endpoints.Games, query, cancellationToken);
            return games.Count == 0 ? null : GameMapper.ToDetail(games[0]);
        });
    }

    public async Task<IReadOnlyList<GameSummaryDto>> GetSummariesAsync(
        IReadOnlyList<long> ids, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ids.Count, IgdbQuery.MaxLimit);

        // Cache per singolo gioco: aggiungere o togliere un preferito non invalida gli altri,
        // quindi IGDB riceve una query solo per i giochi mai visti nell'ultima ora.
        var found = new Dictionary<long, GameSummaryDto>();
        var missing = new List<long>();
        foreach (var id in ids.Distinct())
        {
            if (cache.TryGetValue(SummaryKey(id), out GameSummaryDto? cached) && cached is not null)
            {
                found[id] = cached;
            }
            else
            {
                missing.Add(id);
            }
        }

        if (missing.Count > 0)
        {
            var query = new IgdbQuery()
                .Fields(GameFields.Summary)
                .WhereIdIn(missing)
                .Limit(missing.Count)
                .Build();

            var games = await igdb.QueryAsync<Game>(IGDBClient.Endpoints.Games, query, cancellationToken);
            foreach (var game in games)
            {
                if (game.Id is not { } id)
                {
                    continue;
                }
                var summary = GameMapper.ToSummary(game);
                cache.Set(SummaryKey(id), summary, DetailTtl);
                found[id] = summary;
            }
        }

        return ids.Distinct().Where(found.ContainsKey).Select(id => found[id]).ToArray();
    }

    public async Task<GameDetailDto?> GetRandomAsync(long? excludeId, CancellationToken cancellationToken)
    {
        // IGDB non ha un endpoint "a caso". Si contano i giochi che soddisfano il filtro
        // (il totale cambia lentamente: lo si chiede una volta al giorno) e si prende
        // la posizione numero N, con N casuale, in un ordinamento stabile (per id).
        var total = await GetOrCreateAsync("random:count", LookupTtl, async () =>
        {
            var countQuery = new IgdbQuery()
                .Fields("id")
                .Where(GameFields.MainGamesOnly)
                .Where(RandomFilter)
                .Limit(1)
                .Build();
            var page = await igdb.QueryWithCountAsync<Game>(IGDBClient.Endpoints.Games, countQuery, cancellationToken);
            return page.TotalCount ?? 0;
        });
        if (total <= 0)
        {
            return null;
        }

        GameDetailDto? lastFound = null;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var query = new IgdbQuery()
                .Fields(GameFields.Detail)
                .Where(GameFields.MainGamesOnly)
                .Where(RandomFilter)
                .Sort("id", SortDirection.Ascending)
                .Limit(1)
                .Offset(Random.Shared.Next(total))
                .Build();

            var games = await igdb.QueryAsync<Game>(IGDBClient.Endpoints.Games, query, cancellationToken);
            if (games.Count == 0)
            {
                continue; // il totale in cache può superare di poco quello reale: si riprova
            }

            var game = GameMapper.ToDetail(games[0]);
            cache.Set($"game:{game.Id}", (GameDetailDto?)game, DetailTtl); // "Scopri di più" non rifà la query
            if (game.Id != excludeId)
            {
                return game;
            }
            lastFound = game; // estratto di nuovo lo stesso (raro): si riprova
        }
        return lastFound;
    }

    private static string SummaryKey(long id) => $"summary:{id.ToString(CultureInfo.InvariantCulture)}";

    public Task<IReadOnlyList<LookupDto>> GetGenresAsync(CancellationToken cancellationToken) =>
        GetOrCreateAsync("lookup:genres", LookupTtl, async () =>
        {
            var genres = await igdb.QueryAsync<Genre>(IGDBClient.Endpoints.Genres, LookupQuery(), cancellationToken);
            return ToLookups(genres.Select(g => GameMapper.ToLookup(g.Id, g.Name, g.Slug)));
        });

    public Task<IReadOnlyList<LookupDto>> GetPlatformsAsync(CancellationToken cancellationToken) =>
        GetOrCreateAsync("lookup:platforms", LookupTtl, async () =>
        {
            var platforms = await igdb.QueryAsync<Platform>(IGDBClient.Endpoints.Platforms, LookupQuery(), cancellationToken);
            return ToLookups(platforms.Select(p => GameMapper.ToLookup(p.Id, p.Name, p.Slug)));
        });

    /// <summary>
    /// "Popolari" usa l'endpoint popularity_primitives (metodo consigliato da IGDB):
    /// 1) si leggono gli id dei giochi con il punteggio di popolarità più alto;
    /// 2) si caricano quei giochi con una seconda query e si ripristina l'ordine originale.
    /// </summary>
    private async Task<IReadOnlyList<GameSummaryDto>> GetPopularAsync(int limit, CancellationToken cancellationToken)
    {
        // Ne chiediamo il doppio: alcuni verranno scartati dal filtro "giochi principali con copertina".
        var primitivesQuery = new IgdbQuery()
            .Fields("game_id", "value")
            .Where($"popularity_type = {Num(options.Value.PopularityTypeId)}")
            .Sort("value", SortDirection.Descending)
            .Limit(Math.Min(limit * 2, IgdbQuery.MaxLimit))
            .Build();

        var primitives = await igdb.QueryAsync<PopularityPrimitive>(
            IGDBClient.Endpoints.PopularityPrimitives, primitivesQuery, cancellationToken);

        var rankedIds = primitives
            .Where(p => p.GameId is > 0)
            .Select(p => p.GameId!.Value)
            .Distinct()
            .ToArray();
        if (rankedIds.Length == 0)
        {
            return [];
        }

        var gamesQuery = new IgdbQuery()
            .Fields(GameFields.Summary)
            .WhereIdIn(rankedIds)
            .Where(GameFields.MainGamesOnly)
            .Where("cover != null")
            .Limit(rankedIds.Length)
            .Build();

        var games = await igdb.QueryAsync<Game>(IGDBClient.Endpoints.Games, gamesQuery, cancellationToken);
        var rank = rankedIds.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);

        return games
            .Where(g => g.Id is not null && rank.ContainsKey(g.Id.Value))
            .OrderBy(g => rank[g.Id!.Value])
            .Take(limit)
            .Select(GameMapper.ToSummary)
            .ToArray();
    }

    private string BuildListQuery(GameList list, int limit)
    {
        var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
        var query = new IgdbQuery()
            .Fields(GameFields.Summary)
            .Where(GameFields.MainGamesOnly)
            .Where("cover != null")
            .Limit(limit);

        switch (list)
        {
            case GameList.TopRated:
                query.Where($"total_rating_count >= {Num(MinVotesForTopRated)}")
                    .Sort("total_rating", SortDirection.Descending);
                break;
            case GameList.Upcoming:
                query.Where($"first_release_date > {Num(now)}")
                    .Where("hypes > 0")
                    .Sort("hypes", SortDirection.Descending);
                break;
            case GameList.NewReleases:
                var from = now - (long)TimeSpan.FromDays(NewReleasesWindowDays).TotalSeconds;
                query.Where($"first_release_date <= {Num(now)}")
                    .Where($"first_release_date >= {Num(from)}")
                    .Where("hypes > 0")
                    .Sort("first_release_date", SortDirection.Descending);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(list), list, "Lista non gestita da BuildListQuery.");
        }

        return query.Build();
    }

    private void ApplySort(IgdbQuery query, CatalogSort sort)
    {
        switch (sort)
        {
            case CatalogSort.Popular:
                query.Where("total_rating_count > 0").Sort("total_rating_count", SortDirection.Descending);
                break;
            case CatalogSort.Rating:
                query.Where($"total_rating_count >= {Num(MinVotesForRating)}").Sort("total_rating", SortDirection.Descending);
                break;
            case CatalogSort.Newest:
                var now = timeProvider.GetUtcNow().ToUnixTimeSeconds();
                query.Where($"first_release_date <= {Num(now)}").Sort("first_release_date", SortDirection.Descending);
                break;
            case CatalogSort.Name:
                query.Sort("name", SortDirection.Ascending);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(sort), sort, null);
        }
    }

    private async Task<IReadOnlyList<GameSummaryDto>> QueryGamesAsync(string query, CancellationToken cancellationToken)
    {
        var games = await igdb.QueryAsync<Game>(IGDBClient.Endpoints.Games, query, cancellationToken);
        return games.Select(GameMapper.ToSummary).ToArray();
    }

    private static string LookupQuery() =>
        new IgdbQuery().Fields(GameFields.Lookup).Sort("name", SortDirection.Ascending).Limit(IgdbQuery.MaxLimit).Build();

    private static IReadOnlyList<LookupDto> ToLookups(IEnumerable<LookupDto?> items) =>
        items.OfType<LookupDto>().ToArray();

    private static string Num(long value) => value.ToString(CultureInfo.InvariantCulture);

    private async Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        if (cache.TryGetValue(key, out T? cached))
        {
            return cached!;
        }

        var value = await factory();
        cache.Set(key, value, ttl);
        return value;
    }
}