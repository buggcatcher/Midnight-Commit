using Microsoft.AspNetCore.Http.HttpResults;

namespace MidnightCommit.Api.Features.Games;

/// <summary>
/// Endpoint REST del catalogo. Convenzioni:
/// - risorse al plurale e sostantivi (/games, /genres), verbo HTTP = azione (GET = lettura);
/// - versione nel percorso (/api/v1) per poter evolvere il contratto senza rompere i client;
/// - errori nel formato standard Problem Details (RFC 9457).
/// </summary>
public static class GamesEndpoints
{
    public const string IdConstraint = "long:range(1,2147483647)";
    public static RouteGroupBuilder MapGamesEndpoints(this RouteGroupBuilder api)
    {
        var games = api.MapGroup("/games").WithTags("Games");

        // GET /api/v1/games?search=zelda&genre=12&platform=6&sort=rating&page=1&pageSize=24
        games.MapGet("/", SearchGames)
            .WithName("SearchGames")
            .WithSummary("Catalogo paginato con ricerca, filtri e ordinamento.");

        // GET /api/v1/games/lists/popular?limit=12
        games.MapGet("/lists/{list}", GetList)
            .WithName("GetGameList")
            .WithSummary("Liste curate per la home: popular, top-rated, upcoming, new-releases.");

        // GET /api/v1/games/random?exclude=1942 → un gioco a caso, diverso da "exclude"
        // ("random" non è un numero, quindi non entra in conflitto con /games/{id}).
        games.MapGet("/random", GetRandomGame)
            .WithName("GetRandomGame")
            .WithSummary("Un gioco random tra tutti quelli di IGDB.");

        // GET /api/v1/games/1942
        games.MapGet($"/{{id:{IdConstraint}}}", GetGame)
            .WithName("GetGame")
            .WithSummary("Scheda completa di un gioco.");

        api.MapGet("/genres", GetGenres).WithTags("Lookups").WithName("GetGenres");
        api.MapGet("/platforms", GetPlatforms).WithTags("Lookups").WithName("GetPlatforms");

        return api;
    }

    internal static async Task<Results<Ok<PagedResult<GameSummaryDto>>, ValidationProblem>> SearchGames(
        [AsParameters] CatalogRequest request, IGameCatalogService catalog, CancellationToken cancellationToken)
    {
        if (!CatalogQuery.TryCreate(request, out var query, out var errors))
        {
            return TypedResults.ValidationProblem(errors);
        }
        return TypedResults.Ok(await catalog.SearchAsync(query, cancellationToken));
    }

    internal static async Task<Results<Ok<IReadOnlyList<GameSummaryDto>>, ValidationProblem, NotFound>> GetList(
        string list, int? limit, IGameCatalogService catalog, CancellationToken cancellationToken)
    {
        if (!GameListRoute.TryParse(list, out var gameList))
        {
            return TypedResults.NotFound();
        }

        var take = limit ?? GameListRoute.DefaultLimit;
        if (take is < 1 or > GameListRoute.MaxLimit)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["limit"] = [$"Il limite deve essere compreso tra 1 e {GameListRoute.MaxLimit}."],
            });
        }

        return TypedResults.Ok(await catalog.GetListAsync(gameList, take, cancellationToken));
    }

    internal static async Task<Results<Ok<GameDetailDto>, NotFound>> GetGame(
        long id, IGameCatalogService catalog, CancellationToken cancellationToken)
    {
        var game = await catalog.GetByIdAsync(id, cancellationToken);
        return game is null ? TypedResults.NotFound() : TypedResults.Ok(game);
    }

    internal static async Task<Ok<IReadOnlyList<LookupDto>>> GetGenres(
        IGameCatalogService catalog, CancellationToken cancellationToken) =>
        TypedResults.Ok(await catalog.GetGenresAsync(cancellationToken));

    internal static async Task<Ok<IReadOnlyList<LookupDto>>> GetPlatforms(
        IGameCatalogService catalog, CancellationToken cancellationToken) =>
        TypedResults.Ok(await catalog.GetPlatformsAsync(cancellationToken));

    internal static async Task<Results<Ok<GameDetailDto>, NotFound>> GetRandomGame(
        long? exclude, HttpContext http, IGameCatalogService catalog, CancellationToken cancellationToken)
    {
        // Ogni chiamata deve dare un risultato nuovo: niente cache nel browser o nei proxy.
        http.Response.Headers.CacheControl = "no-store";
        return await catalog.GetRandomAsync(exclude, cancellationToken) is { } game
            ? TypedResults.Ok(game)
            : TypedResults.NotFound();
    }
}
