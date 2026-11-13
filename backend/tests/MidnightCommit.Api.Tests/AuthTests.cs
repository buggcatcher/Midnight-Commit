using System.Text.Json;
using MidnightCommit.Api.Data;
using MidnightCommit.Api.Features.Auth;

namespace MidnightCommit.Api.Tests;

public class AuthTests
{
    [Theory]
    [InlineData("/games/1942", "/games/1942")]
    [InlineData("/games?search=zelda&page=2", "/games?search=zelda&page=2")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("//evil.example/", "/")]
    [InlineData("/\\evil.example/", "/")]
    [InlineData("/ok\\..\\x", "/")]
    [InlineData("games", "/")]
    [InlineData("/a\r\nSet-Cookie: x=1", "/")]
    public void SafeReturnUrl_AcceptsOnlyLocalPaths(string? input, string expected) =>
        Assert.Equal(expected, AuthSetup.SafeReturnUrl(input));

    [Fact]
    public void TwitchProfile_Parse_ReadsHelixUser()
    {
        using var json = JsonDocument.Parse("""
            { "data": [ {
                "id": "141981764", "login": "twitchdev", "display_name": "TwitchDev",
                "email": "dev@example.com", "profile_image_url": "https://static-cdn.jtvnw.net/a.png"
            } ] }
            """);

        var profile = TwitchProfile.Parse(json.RootElement);

        Assert.NotNull(profile);
        Assert.Equal("Twitch", profile.Provider);
        Assert.Equal("141981764", profile.ProviderKey);
        Assert.Equal("twitchdev", profile.Login);
        Assert.Equal("TwitchDev", profile.DisplayName);
        Assert.Equal("dev@example.com", profile.Email);
        Assert.Equal("https://static-cdn.jtvnw.net/a.png", profile.AvatarUrl);
    }

    [Theory]
    [InlineData("""{ "data": [] }""")]
    [InlineData("""{ "data": [ { "login": "senza_id" } ] }""")]
    [InlineData("""{ "data": [ { "id": "1", "login": "  " } ] }""")]
    [InlineData("""{ "error": "Unauthorized" }""")]
    [InlineData("""[]""")]
    public void TwitchProfile_Parse_ReturnsNullWithoutIdOrLogin(string body)
    {
        using var json = JsonDocument.Parse(body);
        Assert.Null(TwitchProfile.Parse(json.RootElement));
    }

    [Fact]
    public void TwitchProfile_Parse_DropsNonHttpsAvatarAndMissingEmail()
    {
        using var json = JsonDocument.Parse("""
            { "data": [ { "id": "1", "login": "a", "profile_image_url": "javascript:alert(1)" } ] }
            """);

        var profile = TwitchProfile.Parse(json.RootElement)!;

        Assert.Null(profile.AvatarUrl);
        Assert.Null(profile.Email);
        Assert.Null(profile.DisplayName);
    }

    [Theory]
    [InlineData("TwitchDev", "twitchdev")]
    [InlineData("  nome_con_spazi ", "nome_con_spazi")]
    [InlineData("ä!?", "utente")]
    [InlineData("", "utente")]
    public void SanitizeUsername_KeepsLowercaseAsciiAndUnderscore(string login, string expected) =>
        Assert.Equal(expected, UserAccounts.SanitizeUsername(login));

    [Fact]
    public void SanitizeUsername_CapsLengthAt50() =>
        Assert.Equal(50, UserAccounts.SanitizeUsername(new string('a', 80)).Length);

    [Theory]
    [InlineData(" Dev@Example.COM ", "dev@example.com")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("non-una-email", null)]
    public void NormalizeEmail_LowercasesAndRejectsInvalid(string? email, string? expected) =>
        Assert.Equal(expected, UserAccounts.NormalizeEmail(email));

    [Fact]
    public void CreatePrincipal_RoundTripsUserId()
    {
        var principal = AuthSetup.CreatePrincipal(new User { Id = 42, Username = "twitchdev" });

        Assert.Equal(42, principal.GetUserId());
        Assert.Equal("twitchdev", principal.Identity!.Name);
        Assert.True(principal.Identity.IsAuthenticated);
    }
}
