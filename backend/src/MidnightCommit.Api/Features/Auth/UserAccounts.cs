using System.Text;
using Microsoft.EntityFrameworkCore;
using MidnightCommit.Api.Data;

namespace MidnightCommit.Api.Features.Auth;

/// <summary>Trova o crea l'utente collegato a un account esterno.</summary>
public sealed class UserAccounts(AppDbContext db, TimeProvider timeProvider)
{
    internal const int UserNameMaxLength = 50;
    internal const int DisplayNameMaxLength = 50;
    internal const int AvatarUrlMaxLength = 512;
    internal const int EmailMaxLength = 255;

    /// <summary>
    /// Primo accesso: crea l'utente e il collegamento. Accessi successivi: ritrova l'utente
    /// dal collegamento (Provider, ProviderKey) e aggiorna nome mostrato e avatar.
    /// L'email del provider viene salvata solo se nessun altro utente la usa già: due account
    /// NON vengono mai uniti automaticamente in base all'email.
    /// </summary>
    public async Task<User> SignInExternalAsync(ExternalProfile profile, CancellationToken cancellationToken)
    {
        var existing = await db.ExternalLogins
            .Where(l => l.Provider == profile.Provider && l.ProviderKey == profile.ProviderKey)
            .Select(l => l.User)
            .SingleOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            existing.DisplayName = Truncate(profile.DisplayName, DisplayNameMaxLength);
            existing.AvatarUrl = FitsOrNull(profile.AvatarUrl, AvatarUrlMaxLength);
            await db.SaveChangesAsync(cancellationToken);
            return existing;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var email = NormalizeEmail(profile.Email);
        if (email is not null && await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            email = null;
        }

        var user = new User
        {
            UserName = await UniqueUserNameAsync(profile.Login, cancellationToken),
            DisplayName = Truncate(profile.DisplayName, DisplayNameMaxLength),
            Email = email,
            AvatarUrl = FitsOrNull(profile.AvatarUrl, AvatarUrlMaxLength),
            CreatedAt = now,
        };
        user.Logins.Add(new UserLogin { Provider = profile.Provider, ProviderKey = profile.ProviderKey, CreatedAt = now });

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        return user;
    }

    public Task<User?> FindAsync(int userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public Task<bool> ExistsAsync(int userId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(u => u.Id == userId, cancellationToken);

    /// <summary>Il login di Twitch è univoco su Twitch, ma potrebbe essere già preso da un utente locale.</summary>
    private async Task<string> UniqueUserNameAsync(string login, CancellationToken cancellationToken)
    {
        var baseName = SanitizeUserName(login);
        var candidate = baseName;
        for (var suffix = 2; await db.Users.AnyAsync(u => u.UserName == candidate, cancellationToken); suffix++)
        {
            var tail = $"_{suffix}";
            candidate = baseName[..Math.Min(baseName.Length, UserNameMaxLength - tail.Length)] + tail;
        }
        return candidate;
    }

    /// <summary>Minuscolo, solo lettere/cifre ASCII e "_", al massimo 50 caratteri; mai vuoto.</summary>
    internal static string SanitizeUserName(string login)
    {
        var sb = new StringBuilder(Math.Min(login.Length, UserNameMaxLength));
        foreach (var c in login.Trim().ToLowerInvariant())
        {
            if (sb.Length == UserNameMaxLength)
            {
                break;
            }
            if (char.IsAsciiLetterOrDigit(c) || c == '_')
            {
                sb.Append(c);
            }
        }
        return sb.Length == 0 ? "utente" : sb.ToString();
    }

    internal static string? NormalizeEmail(string? email)
    {
        var trimmed = email?.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > EmailMaxLength || !trimmed.Contains('@') ? null : trimmed;
    }

    /// <summary>Un URL troncato sarebbe rotto: se è troppo lungo non lo si salva.</summary>
    private static string? FitsOrNull(string? value, int max) => value is { Length: var n } && n <= max ? value : null;

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];
}
