using System.Text.RegularExpressions;
using MidnightCommit.Api.Infrastructure.Igdb;
using IGDB;
using IGDB.Models;

namespace MidnightCommit.Api.Features.Games;

/// <summary>
/// Converte i modelli IGDB (IGDB.Models.*) nei DTO dell'API.
/// È l'unico punto in cui la forma dei dati IGDB "tocca" il nostro contratto.
/// </summary>
internal static partial class GameMapper
{
    public static GameSummaryDto ToSummary(Game game) => new(
        Id: game.Id ?? 0,
        Name: string.IsNullOrWhiteSpace(game.Name) ? "Senza titolo" : game.Name,
        Slug: game.Slug,
        CoverUrl: IgdbImages.Url(game.Cover?.Value?.ImageId, ImageSize.CoverBig),
        ReleaseDate: ToDate(game.FirstReleaseDate),
        Rating: Round(game.TotalRating),
        RatingCount: game.TotalRatingCount,
        Genres: Names(game.Genres?.Values, g => g.Name),
        Platforms: Names(game.Platforms?.Values, p => string.IsNullOrWhiteSpace(p.Abbreviation) ? p.Name : p.Abbreviation));

    public static GameDetailDto ToDetail(Game game)
    {
        var summary = ToSummary(game);
        var companies = game.InvolvedCompanies?.Values ?? [];

        var artworkId = game.Artworks?.Values?.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.ImageId))?.ImageId;
        var screenshots = (game.Screenshots?.Values ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.ImageId))
            .Select(s => new ScreenshotDto(
                IgdbImages.Url(s.ImageId, ImageSize.ScreenshotMed)!,
                IgdbImages.Url(s.ImageId, ImageSize.HD1080)!))
            .ToArray();

        return new GameDetailDto(
            Id: summary.Id,
            Name: summary.Name,
            Slug: summary.Slug,
            Summary: game.Summary,
            Storyline: game.Storyline,
            CoverUrl: summary.CoverUrl,
            BackgroundUrl: IgdbImages.Url(artworkId, ImageSize.HD1080)
                ?? screenshots.FirstOrDefault()?.FullUrl,
            ReleaseDate: summary.ReleaseDate,
            Rating: summary.Rating,
            RatingCount: summary.RatingCount,
            CriticRating: Round(game.AggregatedRating),
            Genres: summary.Genres,
            Themes: Names(game.Themes?.Values, t => t.Name),
            GameModes: Names(game.GameModes?.Values, m => m.Name),
            Platforms: Names(game.Platforms?.Values, p => p.Name),
            Developers: Names(companies.Where(c => c.Developer == true), c => c.Company?.Value?.Name),
            Publishers: Names(companies.Where(c => c.Publisher == true), c => c.Company?.Value?.Name),
            Screenshots: screenshots,
            Videos: (game.Videos?.Values ?? [])
                .Where(v => v.VideoId is not null && YouTubeId().IsMatch(v.VideoId))
                .Select(v => new VideoDto(v.VideoId, v.Name))
                .ToArray(),
            Websites: Names(game.Websites?.Values, w => IsHttpUrl(w.Url) ? w.Url : null),
            SimilarGames: (game.SimilarGames?.Values ?? []).Select(ToSummary).ToArray(),
            IgdbUrl: IsHttpUrl(game.Url) ? game.Url : null);
    }

    public static LookupDto? ToLookup(long? id, string? name, string? slug) =>
        id is > 0 && !string.IsNullOrWhiteSpace(name) ? new LookupDto(id.Value, name, slug) : null;

    private static DateOnly? ToDate(DateTimeOffset? value) =>
        value is null ? null : DateOnly.FromDateTime(value.Value.UtcDateTime);

    private static int? Round(double? value) =>
        value is null ? null : (int)Math.Round(value.Value, MidpointRounding.AwayFromZero);

    private static string[] Names<T>(IEnumerable<T>? items, Func<T, string?> selector) =>
        items is null
            ? []
            : items.Select(selector)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

    private static bool IsHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    // Gli id YouTube sono di 11 caratteri [A-Za-z0-9_-]. Validarli impedisce che un valore
    // inatteso finisca nell'URL dell'iframe incorporato dal frontend.
    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex YouTubeId();
}
