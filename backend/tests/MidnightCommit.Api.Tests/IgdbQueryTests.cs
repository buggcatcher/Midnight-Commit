using MidnightCommit.Api.Infrastructure.Igdb;

namespace MidnightCommit.Api.Tests;

public class IgdbQueryTests
{
    [Fact]
    public void Build_ComposesClausesInApicalypseOrder()
    {
        var query = new IgdbQuery()
            .Fields("id", "name")
            .Where("rating > 80")
            .Where("cover != null")
            .Sort("rating", SortDirection.Descending)
            .Limit(10)
            .Offset(20)
            .Build();

        Assert.Equal("fields id,name; where rating > 80 & cover != null; sort rating desc; limit 10; offset 20;", query);
    }

    [Fact]
    public void Build_WithSearch_OmitsSortBecauseIgdbDoesNotSupportIt()
    {
        var query = new IgdbQuery()
            .Fields("id")
            .Search("zelda")
            .Sort("name", SortDirection.Ascending)
            .Build();

        Assert.Equal("fields id; search \"zelda\";", query);
    }

    [Theory]
    [InlineData("zelda", "\"zelda\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("back\\slash", "\"back\\\\slash\"")]
    [InlineData("line\nbreak", "\"linebreak\"")]
    public void Quote_EscapesSpecialCharacters(string input, string expected)
    {
        Assert.Equal(expected, IgdbQuery.Quote(input));
    }

    [Fact]
    public void Search_PreventsQueryInjection()
    {
        var query = new IgdbQuery().Fields("id").Search("x\"; fields *; where id = 1; \"").Build();

        // Il termine resta un'unica stringa letterale: nessun nuovo "fields" eseguibile.
        Assert.Equal("fields id; search \"x\\\"; fields *; where id = 1; \\\"\";", query);
    }

    [Fact]
    public void WhereIdIn_FormatsIdList()
    {
        var query = new IgdbQuery().Fields("id").WhereIdIn([3, 1, 2]).Build();

        Assert.Equal("fields id; where id = (3,1,2);", query);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(IgdbQuery.MaxLimit + 1)]
    public void Limit_OutOfRange_Throws(int limit)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new IgdbQuery().Limit(limit));
    }

    [Fact]
    public void Build_WithoutFields_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new IgdbQuery().Build());
    }
}
