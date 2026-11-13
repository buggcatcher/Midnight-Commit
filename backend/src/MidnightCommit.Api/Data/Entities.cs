namespace MidnightCommit.Api.Data;

/// <summary>
/// Utente dell'applicazione. Può entrare con un provider esterno (Twitch, in futuro Google…)
/// e/o, in futuro, con email e password: per questo Email e PasswordHash sono facoltativi.
/// </summary>
public class User
{
    public int Id { get; set; }

    /// <summary>Nome univoco e stabile (per Twitch: il login, minuscolo).</summary>
    public string Username { get; set; } = "";

    /// <summary>Nome mostrato nell'interfaccia (per Twitch: display_name, con le maiuscole).</summary>
    public string? DisplayName { get; set; }

    /// <summary>Null per gli utenti che non l'hanno fornita. Univoca quando presente.</summary>
    public string? Email { get; set; }

    /// <summary>Null per gli utenti che entrano solo con un provider esterno.</summary>
    public string? PasswordHash { get; set; }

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
