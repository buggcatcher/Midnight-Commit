namespace MidnightCommit.Api.Features.Games;

/// <summary>Liste curate mostrate nella home dello store.</summary>
public enum GameList
{
    Popular,
    TopRated,
    Upcoming,
    NewReleases,
}

public static class GameListRoute
{
    public const int DefaultLimit = 12;
    public const int MaxLimit = 50;

    // Nomi usati nell'URL (kebab-case), es. /api/v1/games/lists/top-rated
    private static readonly Dictionary<string, GameList> ByRoute = new(StringComparer.OrdinalIgnoreCase)
    {
        ["popular"] = GameList.Popular,
        ["top-rated"] = GameList.TopRated,
        ["upcoming"] = GameList.Upcoming,
        ["new-releases"] = GameList.NewReleases,
    };

    public static IEnumerable<string> RouteNames => ByRoute.Keys;

    public static bool TryParse(string? value, out GameList list) =>
        ByRoute.TryGetValue(value ?? string.Empty, out list);
}
