using MidnightCommit.Api.Features.Games;
using IGDB;
using IGDB.Models;

namespace MidnightCommit.Api.Tests;

public class GameMapperTests
{
    [Fact]
    public void ToSummary_MapsExpandedFieldsAndBuildsHttpsImageUrl()
    {
        var game = new Game
        {
            Id = 1942,
            Name = "The Witcher 3: Wild Hunt",
            Slug = "the-witcher-3-wild-hunt",
            Cover = new IdentityOrValue<Cover>(new Cover { ImageId = "co1wyy" }),
            FirstReleaseDate = new DateTimeOffset(2015, 5, 19, 0, 0, 0, TimeSpan.Zero),
            TotalRating = 92.55,
            TotalRatingCount = 3000,
            Genres = new IdentitiesOrValues<Genre>(new[] { new Genre { Name = "RPG" }, new Genre { Name = "rpg" } }),
            Platforms = new IdentitiesOrValues<Platform>(new[]
            {
                new Platform { Name = "PC (Microsoft Windows)", Abbreviation = "PC" },
                new Platform { Name = "Xbox One" },
            }),
        };

        var dto = GameMapper.ToSummary(game);

        Assert.Equal(1942, dto.Id);
        Assert.Equal("https://images.igdb.com/igdb/image/upload/t_cover_big/co1wyy.jpg", dto.CoverUrl);
        Assert.Equal(new DateOnly(2015, 5, 19), dto.ReleaseDate);
        Assert.Equal(93, dto.Rating);
        Assert.Equal(new[] { "RPG" }, dto.Genres); // duplicati rimossi senza distinguere maiuscole
        Assert.Equal(new[] { "PC", "Xbox One" }, dto.Platforms); // abbreviazione se disponibile
    }

    [Fact]
    public void ToSummary_WithOnlyIdsNotExpanded_ReturnsEmptyCollections()
    {
        var game = new Game
        {
            Id = 1,
            Name = "Id only",
            Cover = new IdentityOrValue<Cover>(123),
            Genres = new IdentitiesOrValues<Genre>(new long[] { 5, 12 }),
        };

        var dto = GameMapper.ToSummary(game);

        Assert.Null(dto.CoverUrl);
        Assert.Empty(dto.Genres);
        Assert.Empty(dto.Platforms);
    }

    [Fact]
    public void ToDetail_SplitsCompaniesAndFiltersInvalidVideosAndUrls()
    {
        var game = new Game
        {
            Id = 7,
            Name = "Detail",
            Url = "https://www.igdb.com/games/detail",
            InvolvedCompanies = new IdentitiesOrValues<InvolvedCompany>(new[]
            {
                new InvolvedCompany { Developer = true, Company = new IdentityOrValue<Company>(new Company { Name = "Dev Studio" }) },
                new InvolvedCompany { Publisher = true, Company = new IdentityOrValue<Company>(new Company { Name = "Big Publisher" }) },
            }),
            Videos = new IdentitiesOrValues<GameVideo>(new[]
            {
                new GameVideo { VideoId = "dQw4w9WgXcQ", Name = "Trailer" },
                new GameVideo { VideoId = "\"><script>", Name = "Bad" },
            }),
            Websites = new IdentitiesOrValues<Website>(new[]
            {
                new Website { Url = "https://example.com" },
                new Website { Url = "javascript:alert(1)" },
            }),
            Screenshots = new IdentitiesOrValues<Screenshot>(new[] { new Screenshot { ImageId = "sc1" } }),
        };

        var dto = GameMapper.ToDetail(game);

        Assert.Equal(new[] { "Dev Studio" }, dto.Developers);
        Assert.Equal(new[] { "Big Publisher" }, dto.Publishers);
        Assert.Equal("dQw4w9WgXcQ", Assert.Single(dto.Videos).YouTubeId);
        Assert.Equal(new[] { "https://example.com" }, dto.Websites);
        // Nessun artwork: lo sfondo ripiega sul primo screenshot.
        Assert.Equal("https://images.igdb.com/igdb/image/upload/t_1080p/sc1.jpg", dto.BackgroundUrl);
        Assert.Equal("https://images.igdb.com/igdb/image/upload/t_screenshot_med/sc1.jpg", dto.Screenshots[0].ThumbnailUrl);
    }
}
