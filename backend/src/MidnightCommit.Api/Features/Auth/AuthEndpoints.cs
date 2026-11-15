using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace MidnightCommit.Api.Features.Auth;

/// <summary>Utente collegato, come lo vede il frontend (GET /api/v1/auth/me).</summary>
public sealed record AuthUserDto(int Id, string UserName, string? DisplayName, string? AvatarUrl, string? Email);

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Auth");

        // GET /api/v1/auth/login/twitch?returnUrl=/games/1942
        // È una navigazione del browser (un link), non una chiamata fetch: risponde con un redirect a Twitch.
        auth.MapGet("/login/twitch", LoginWithTwitch)
            .WithName("LoginWithTwitch")
            .WithSummary("Avvia il login con Twitch e, al termine, torna a returnUrl.");

        // GET /api/v1/auth/me → 200 con l'utente, 401 se nessuno è collegato
        auth.MapGet("/me", GetMe)
            .WithName("GetCurrentUser")
            .WithSummary("Utente collegato.");

        // POST /api/v1/auth/logout → 204. POST e non GET: un GET potrebbe essere attivato da un <img> di un altro sito.
        auth.MapPost("/logout", (Delegate)Logout) // il cast evita che venga scambiato per un RequestDelegate
            .WithName("Logout")
            .WithSummary("Chiude la sessione cancellando il cookie.");

        return api;
    }

    internal static ChallengeHttpResult LoginWithTwitch(string? returnUrl) =>
        TypedResults.Challenge(
            new AuthenticationProperties { RedirectUri = AuthSetup.SafeReturnUrl(returnUrl) },
            [AuthSetup.TwitchScheme]);

    internal static async Task<Results<Ok<AuthUserDto>, UnauthorizedHttpResult>> GetMe(
        HttpContext http, ClaimsPrincipal principal, UserAccounts accounts, CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId)
        {
            return TypedResults.Unauthorized();
        }

        var user = await accounts.FindAsync(userId, cancellationToken);
        if (user is null)
        {
            // Cookie valido ma utente non più presente (per esempio dopo `docker compose down -v`).
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(new AuthUserDto(user.Id, user.UserName!, user.DisplayName, user.AvatarUrl, user.Email));
    }

    internal static async Task<NoContent> Logout(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return TypedResults.NoContent();
    }
}
