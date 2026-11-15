using Microsoft.AspNetCore.Identity;

namespace MidnightCommit.Api.Data;

/// <summary>
/// Utente dell'applicazione. Eredita da IdentityUser<int>, che fornisce già:
/// Id, UserName, Email, PasswordHash, EmailConfirmed, SecurityStamp e i campi del lockout.
/// Gli utenti Twitch hanno PasswordHash nullo; gli utenti locali hanno la password.
/// </summary>
public class User : IdentityUser<int>
{
    /// <summary>Nome mostrato nell'interfaccia (per Twitch: display_name, con le maiuscole).</summary>
    public string? DisplayName { get; set; }

    public string? AvatarUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Favorite> Favorites { get; set; } = new();

    public List<UserLogin> Logins { get; set; } = new();
}

/// <summary>
/// Collegamento fra un utente e un account esterno: (Provider, ProviderKey) identifica
/// l'account sul provider, per esempio ("Twitch", "141981764"). Un utente può averne più d'uno.
/// </summary>
public class UserLogin
{
    public string Provider { get; set; } = "";
    public string ProviderKey { get; set; } = "";
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Favorite
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public long IgdbGameId { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}