namespace MidnightCommit.Api.Features.Games;

// DTO (Data Transfer Object): il "contratto" JSON esposto al frontend.
// Non esponiamo i modelli IGDB direttamente: così il frontend non dipende dalla
// struttura di IGDB (che può cambiare) e riceve solo i dati che usa, già pronti
// (URL immagini assoluti, date senza orario, voti arrotondati).

/// <summary>Gioco in forma compatta, per griglie e liste.</summary>
public sealed record GameSummaryDto(
    long Id,
    string Name,
    string? Slug,
    string? CoverUrl,
    DateOnly? ReleaseDate,
    int? Rating,
    int? RatingCount,
    IReadOnlyList<string> Genres,
    IReadOnlyList<string> Platforms);

/// <summary>Scheda completa di un gioco.</summary>
public sealed record GameDetailDto(
    long Id,
    string Name,
    string? Slug,
    string? Summary,
    string? Storyline,
    string? CoverUrl,
    string? BackgroundUrl,
    DateOnly? ReleaseDate,
    int? Rating,
    int? RatingCount,
    int? CriticRating,
    IReadOnlyList<string> Genres,
    IReadOnlyList<string> Themes,
    IReadOnlyList<string> GameModes,
    IReadOnlyList<string> Platforms,
    IReadOnlyList<string> Developers,
    IReadOnlyList<string> Publishers,
    IReadOnlyList<ScreenshotDto> Screenshots,
    IReadOnlyList<VideoDto> Videos,
    IReadOnlyList<string> Websites,
    IReadOnlyList<GameSummaryDto> SimilarGames,
    string? IgdbUrl);

public sealed record ScreenshotDto(string ThumbnailUrl, string FullUrl);

public sealed record VideoDto(string YouTubeId, string? Name);

/// <summary>Voce di una tabella di lookup (generi, piattaforme) usata per i filtri.</summary>
public sealed record LookupDto(long Id, string Name, string? Slug);

/// <summary>Pagina di risultati.</summary>
/// <param name="TotalCount">Totale dei risultati (null se IGDB non lo comunica).</param>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int? TotalCount,
    int? TotalPages);
