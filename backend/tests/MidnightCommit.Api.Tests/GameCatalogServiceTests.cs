using MidnightCommit.Api.Features.Games;
using MidnightCommit.Api.Infrastructure.Igdb;
using IGDB;
using IGDB.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace MidnightCommit.Api.Tests;

public class GameCatalogServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeIgdbGateway _igdb = new();
    private readonly GameCatalogService _service;

    public GameCatalogServiceTests()
    {
        _service = new GameCatalogService(
            _igdb,
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new IgdbOptions { ClientId = "id", ClientSecret = "secret", PopularityTypeId = 1 }),
            new FixedTimeProvider(Now));
    }

    [Fact]
    public async Task SearchAsync_TranslatesPagingFiltersAndSortIntoApicalypse()
    {
        _igdb.CountedGames = new IgdbPage<Game>([new Game { Id = 1, Name = "A" }], TotalCount: 49);

        var result = await _service.SearchAsync(
            new CatalogQuery(null, GenreId: 12, PlatformId: 6, CatalogSort.Newest, Page: 3, PageSize: 10),
            CancellationToken.None);

        var (endpoint, query) = Assert.Single(_igdb.Calls);
        Assert.Equal(IGDBClient.Endpoints.Games, endpoint);
        Assert.Contains("genres = (12)", query);
        Assert.Contains("platforms = (6)", query);
        Assert.Contains($"first_release_date <= {Now.ToUnixTimeSeconds()}", query);
        Assert.Contains("sort first_release_date desc;", query);
        Assert.Contains("limit 10; offset 20;", query);
        Assert.Equal(49, result.TotalCount);
        Assert.Equal(5, result.TotalPages);
        Assert.Equal(3, result.Page);
    }

    [Fact]
    public async Task SearchAsync_WithSearchTerm_UsesSearchAndNoSort()
    {
        _igdb.CountedGames = new IgdbPage<Game>([], TotalCount: 0);

        await _service.SearchAsync(
            new CatalogQuery("halo", null, null, CatalogSort.Name, 1, 24), CancellationToken.None);

        var (_, query) = Assert.Single(_igdb.Calls);
        Assert.Contains("search \"halo\";", query);
        Assert.DoesNotContain("sort", query);
    }

    [Fact]
    public async Task GetListAsync_Popular_KeepsPopularityOrderAndCachesResult()
    {
        _igdb.Primitives = [Primitive(30), Primitive(10), Primitive(20)];
        // IGDB restituisce i giochi in un ordine qualsiasi: il servizio deve riordinarli.
        _igdb.Games = [Game(10), Game(20), Game(30)];

        var first = await _service.GetListAsync(GameList.Popular, limit: 2, CancellationToken.None);
        var second = await _service.GetListAsync(GameList.Popular, limit: 2, CancellationToken.None);

        Assert.Equal(new long[] { 30, 10 }, first.Select(g => g.Id).ToArray());
        Assert.Same(first, second);
        Assert.Equal(2, _igdb.Calls.Count); // primitives + games, poi solo cache
        Assert.Equal(IGDBClient.Endpoints.PopularityPrimitives, _igdb.Calls[0].Endpoint);
        Assert.Contains("where popularity_type = 1;", _igdb.Calls[0].Query);
        Assert.Contains("id = (30,10,20)", _igdb.Calls[1].Query);
    }

    [Fact]
    public async Task GetListAsync_Upcoming_FiltersFutureReleasesSortedByHype()
    {
        _igdb.Games = [Game(1)];

        await _service.GetListAsync(GameList.Upcoming, limit: 5, CancellationToken.None);

        var (_, query) = Assert.Single(_igdb.Calls);
        Assert.Contains($"first_release_date > {Now.ToUnixTimeSeconds()}", query);
        Assert.Contains("sort hypes desc;", query);
        Assert.Contains("limit 5;", query);
    }

    [Fact]
    public async Task GetByIdAsync_UnknownGame_ReturnsNull()
    {
        _igdb.Games = [];

        var game = await _service.GetByIdAsync(999, CancellationToken.None);

        Assert.Null(game);
        Assert.Contains("where id = 999;", Assert.Single(_igdb.Calls).Query);
    }

    [Fact]
    public async Task GetSummariesAsync_KeepsRequestedOrderSkipsUnknownAndQueriesOnlyMissing()
    {
        _igdb.Games = [Game(20), Game(10)]; // 99 non esiste su IGDB

        var first = await _service.GetSummariesAsync([10, 99, 20], CancellationToken.None);
        Assert.Equal(new long[] { 10, 20 }, first.Select(g => g.Id).ToArray());
        Assert.Contains("id = (10,99,20)", Assert.Single(_igdb.Calls).Query);

        // 10 e 20 sono in cache: la seconda query chiede solo il gioco nuovo (e 99, mai trovato).
        _igdb.Games = [Game(30)];
        var second = await _service.GetSummariesAsync([30, 20, 10, 99], CancellationToken.None);
        Assert.Equal(new long[] { 30, 20, 10 }, second.Select(g => g.Id).ToArray());
        Assert.Equal(2, _igdb.Calls.Count);
        Assert.Contains("id = (30,99)", _igdb.Calls[1].Query);
    }

    [Fact]
    public async Task GetRandomAsync_CountsOnceThenPicksRandomOffsetAmongAllGames()
    {
        _igdb.CountedGames = new IgdbPage<Game>([], TotalCount: 250_000);
        _igdb.Games = [Game(42)];

        var first = await _service.GetRandomAsync(excludeId: null, CancellationToken.None);
        var second = await _service.GetRandomAsync(excludeId: null, CancellationToken.None);

        Assert.Equal(42, first!.Id);
        Assert.Equal(42, second!.Id);

        // Conteggio una volta sola (in cache), poi una query per estrazione.
        var countQueries = _igdb.Calls.Where(c => c.Query.StartsWith("fields id;")).ToList();
        Assert.Single(countQueries);
        var picks = _igdb.Calls.Except(countQueries).Select(c => c.Query).ToList();
        Assert.Equal(2, picks.Count);
        foreach (var query in picks)
        {
            Assert.Contains("cover != null", query);
            Assert.Contains("sort id asc;", query);
            var offset = int.Parse(System.Text.RegularExpressions.Regex.Match(query, @"offset (\d+);").Groups[1].Value);
            Assert.InRange(offset, 0, 249_999);
        }
    }

    [Fact]
    public async Task GetRandomAsync_RetriesWhenItDrawsTheExcludedGame()
    {
        _igdb.CountedGames = new IgdbPage<Game>([], TotalCount: 1000);
        _igdb.Games = [Game(7)]; // estrae sempre il 7, che è quello da escludere

        var game = await _service.GetRandomAsync(excludeId: 7, CancellationToken.None);

        Assert.Equal(7, game!.Id); // dopo 3 tentativi restituisce comunque un gioco
        Assert.Equal(1 + 3, _igdb.Calls.Count); // conteggio + 3 estrazioni
    }

    [Fact]
    public async Task GetRandomAsync_ReturnsNullWhenThereAreNoGames()
    {
        _igdb.CountedGames = new IgdbPage<Game>([], TotalCount: 0);
        Assert.Null(await _service.GetRandomAsync(excludeId: null, CancellationToken.None));
    }

    private static Game Game(long id) => new() { Id = id, Name = $"Game {id}" };

    private static PopularityPrimitive Primitive(long gameId) => new() { GameId = gameId, Value = 1 };

    private sealed class FakeIgdbGateway : IIgdbGateway
    {
        public List<(string Endpoint, string Query)> Calls { get; } = [];
        public IReadOnlyList<Game> Games { get; set; } = [];
        public IReadOnlyList<PopularityPrimitive> Primitives { get; set; } = [];
        public IgdbPage<Game> CountedGames { get; set; } = new([], 0);

        public Task<IReadOnlyList<T>> QueryAsync<T>(string endpoint, string query, CancellationToken cancellationToken)
        {
            Calls.Add((endpoint, query));
            if (typeof(T) == typeof(PopularityPrimitive))
            {
                return Task.FromResult((IReadOnlyList<T>)Primitives);
            }

            // Come IGDB: "where id = N;" restituisce solo quel gioco.
            var single = System.Text.RegularExpressions.Regex.Match(query, @"where id = (\d+);");
            IReadOnlyList<Game> games = single.Success
                ? Games.Where(g => g.Id == long.Parse(single.Groups[1].Value)).ToArray()
                : Games;
            return Task.FromResult((IReadOnlyList<T>)games);
        }

        public Task<IgdbPage<T>> QueryWithCountAsync<T>(string endpoint, string query, CancellationToken cancellationToken)
        {
            Calls.Add((endpoint, query));
            return Task.FromResult((IgdbPage<T>)(object)CountedGames);
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}