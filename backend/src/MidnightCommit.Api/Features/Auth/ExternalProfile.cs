using System.Text.Json;

namespace MidnightCommit.Api.Features.Auth;

/// <summary>Dati di un account esterno, normalizzati e indipendenti dal provider.</summary>
public sealed record ExternalProfile(
    string Provider,
    string ProviderKey,
    string Login,
    string? DisplayName,
    string? Email,
    string? AvatarUrl);

/// <summary>Lettura della risposta di <c>GET https://api.twitch.tv/helix/users</c>.</summary>
public static class TwitchProfile
{
    public const string Provider = "Twitch";

    /// <summary>
    /// La risposta ha la forma <c>{ "data": [ { "id", "login", "display_name", "email", "profile_image_url" } ] }</c>.
    /// Restituisce null se manca l'id o il login, cioè i due campi indispensabili.
    /// </summary>
    public static ExternalProfile? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("data", out var data)
            || data.ValueKind != JsonValueKind.Array
            || data.GetArrayLength() == 0)
        {
            return null;
        }

        var user = data[0];
        var id = Text(user, "id");
        var login = Text(user, "login");
        if (id is null || login is null)
        {
            return null;
        }

        return new ExternalProfile(
            Provider,
            id,
            login,
            Text(user, "display_name"),
            Text(user, "email"),
            HttpsUrl(Text(user, "profile_image_url")));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim()
            : null;

    private static string? HttpsUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? url : null;
}
