namespace MidnightCommit.Api.Features.Games;

/// <summary>
/// Campi richiesti a IGDB. Chiedere solo i campi necessari (invece di "fields *")
/// riduce la dimensione delle risposte e i tempi. La notazione "a.b" espande una
/// relazione: es. "cover.image_id" restituisce l'oggetto cover con il solo image_id.
/// </summary>
internal static class GameFields
{
    public static readonly string[] Summary =
    [
        "id", "name", "slug", "cover.image_id", "first_release_date",
        "total_rating", "total_rating_count", "genres.name",
        "platforms.name", "platforms.abbreviation",
    ];

    public static readonly string[] Detail =
    [
        .. Summary,
        "summary", "storyline", "url", "aggregated_rating",
        "artworks.image_id", "screenshots.image_id",
        "videos.video_id", "videos.name",
        "themes.name", "game_modes.name", "websites.url",
        "involved_companies.company.name", "involved_companies.developer", "involved_companies.publisher",
        "similar_games.name", "similar_games.slug", "similar_games.cover.image_id",
        "similar_games.first_release_date", "similar_games.total_rating", "similar_games.total_rating_count",
    ];

    public static readonly string[] Lookup = ["id", "name", "slug"];

    /// <summary>
    /// Filtro "giochi principali": esclude DLC, bundle, mod, episodi, port e le edizioni
    /// alternative (version_parent). Id da IGDB <c>game_types</c>:
    /// 0 gioco principale, 4 espansione standalone, 8 remake, 9 remaster, 10 expanded game.
    /// </summary>
    public const string MainGamesOnly = "game_type = (0,4,8,9,10) & version_parent = null";
}
