using MidnightCommit.Api.Features.Games;

namespace MidnightCommit.Api.Tests;

public class CatalogQueryTests
{
    [Fact]
    public void TryCreate_EmptyRequest_UsesDefaults()
    {
        var ok = CatalogQuery.TryCreate(new CatalogRequest(), out var query, out var errors);

        Assert.True(ok);
        Assert.Empty(errors);
        Assert.Null(query.Search);
        Assert.Equal(CatalogSort.Popular, query.Sort);
        Assert.Equal(1, query.Page);
        Assert.Equal(CatalogQuery.DefaultPageSize, query.PageSize);
        Assert.Equal(0, query.Offset);
    }

    [Fact]
    public void TryCreate_NormalizesSearchAndParsesSortCaseInsensitive()
    {
        var ok = CatalogQuery.TryCreate(
            new CatalogRequest { Search = "  Hollow Knight ", Sort = "RATING", Page = 3, PageSize = 10 },
            out var query, out _);

        Assert.True(ok);
        Assert.Equal("Hollow Knight", query.Search);
        Assert.Equal(CatalogSort.Rating, query.Sort);
        Assert.Equal(20, query.Offset);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("name,rating")]
    [InlineData("price")]
    public void TryCreate_SortAcceptsOnlyDocumentedNames(string sort)
    {
        var ok = CatalogQuery.TryCreate(new CatalogRequest { Sort = sort }, out _, out var errors);

        Assert.False(ok);
        Assert.True(errors.ContainsKey("Sort"));
    }

    [Fact]
    public void TryCreate_WhitespaceSearch_IsTreatedAsNoSearch()
    {
        CatalogQuery.TryCreate(new CatalogRequest { Search = "   " }, out var query, out _);

        Assert.Null(query.Search);
    }

    [Fact]
    public void TryCreate_InvalidValues_ReturnsOneErrorPerField()
    {
        var ok = CatalogQuery.TryCreate(
            new CatalogRequest
            {
                Search = new string('a', CatalogQuery.MaxSearchLength + 1),
                Genre = 0,
                Platform = -5,
                Sort = "price",
                Page = 0,
                PageSize = CatalogQuery.MaxPageSize + 1,
            },
            out _, out var errors);

        Assert.False(ok);
        Assert.Equal(
            new[] { "Genre", "Page", "PageSize", "Platform", "Search", "Sort" },
            errors.Keys.Order().ToArray());
    }
}
