using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MidnightCommit.Api.Data;
using MidnightCommit.Api.Features.Auth;
using MidnightCommit.Api.Features.Games;
using MidnightCommit.Api.Infrastructure.Igdb;

namespace MidnightCommit.Api.Features.Favorites;

/// <summary>
/// Preferiti dell'utente collegato. Tutte le rotte richiedono il cookie di sessione (401 senza).
/// Il database salva solo l'id IGDB del gioco: nome, copertina e voto si leggono da IGDB (con cache),
/// così restano aggiornati e non si duplicano dati che non sono nostri.
/// </summary>
public static class FavoritesEndpoints
{
    /// <summary>Limite per utente: una sola query IGDB carica al massimo 500 giochi.</summary>
    public const int MaxFavorites = IgdbQuery.MaxLimit;

    public static RouteGroupBuilder MapFavoritesEndpoints(this RouteGroupBuilder api)
    {
        var favorites = api.MapGroup("/favorites").WithTags("Favorites").RequireAuthorization();

        // GET /api/v1/favorites → schede dei giochi, dal più recente
        favorites.MapGet("/", GetFavorites).WithName("GetFavorites");

        // GET /api/v1/favorites/ids → solo gli id, per disegnare i cuori su tutte le pagine
        favorites.MapGet("/ids", GetFavoriteIds).WithName("GetFavoriteIds");

        // PUT /api/v1/favorites/1942 → aggiunge (idempotente: ripeterlo non cambia nulla)
        favorites.MapPut($"/{{gameId:{GamesEndpoints.IdConstraint}}}", AddFavorite).WithName("AddFavorite");

        // DELETE /api/v1/favorites/1942 → rimuove (idempotente)
        favorites.MapDelete($"/{{gameId:{GamesEndpoints.IdConstraint}}}", RemoveFavorite).WithName("RemoveFavorite");
        
        return api;
    }

    internal static async Task<Ok<IReadOnlyList<GameSummaryDto>>> GetFavorites(
        ClaimsPrincipal principal, AppDbContext db, IGameCatalogService catalog, CancellationToken cancellationToken)
    {
        var ids = await IdsAsync(db, principal.GetUserId(), cancellationToken);
        return TypedResults.Ok(ids.Count == 0 ? [] : await catalog.GetSummariesAsync(ids, cancellationToken));
    }

    internal static async Task<Ok<List<long>>> GetFavoriteIds(
        ClaimsPrincipal principal, AppDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await IdsAsync(db, principal.GetUserId(), cancellationToken));

    internal static async Task<Results<NoContent, NotFound, UnauthorizedHttpResult, Conflict<ProblemDetails>>> AddFavorite(
        long gameId, HttpContext http, ClaimsPrincipal principal, AppDbContext db, UserAccounts accounts,
        IGameCatalogService catalog, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (principal.GetUserId() is not { } userId || !await accounts.ExistsAsync(userId, cancellationToken))
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return TypedResults.Unauthorized();
        }

        var favorites = db.Favorites.Where(f => f.UserId == userId);
        if (await favorites.AnyAsync(f => f.IgdbGameId == gameId, cancellationToken))
        {
            return TypedResults.NoContent();
        }
        if (await favorites.CountAsync(cancellationToken) >= MaxFavorites)
        {
            return TypedResults.Conflict(new ProblemDetails
            {
                Title = "Troppi preferiti",
                Detail = $"Si possono salvare al massimo {MaxFavorites} giochi.",
                Status = StatusCodes.Status409Conflict,
            });
        }

        // Si accettano solo giochi che esistono davvero (la scheda resta in cache un'ora).
        if (await catalog.GetByIdAsync(gameId, cancellationToken) is null)
        {
            return TypedResults.NotFound();
        }

        db.Favorites.Add(new Favorite
        {
            UserId = userId,
            IgdbGameId = gameId,
            AddedAt = timeProvider.GetUtcNow().UtcDateTime,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Due richieste contemporanee per lo stesso gioco: se l'altra ha già inserito la riga
            // il risultato è quello voluto; altrimenti l'errore è reale e va propagato.
            if (!await favorites.AnyAsync(f => f.IgdbGameId == gameId, cancellationToken))
            {
                throw;
            }
        }
        return TypedResults.NoContent();
    }

    internal static async Task<NoContent> RemoveFavorite(
        long gameId, ClaimsPrincipal principal, AppDbContext db, CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        await db.Favorites
            .Where(f => f.UserId == userId && f.IgdbGameId == gameId)
            .ExecuteDeleteAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static Task<List<long>> IdsAsync(AppDbContext db, int? userId, CancellationToken cancellationToken) =>
        db.Favorites
            .Where(f => f.UserId == userId)
            .OrderByDescending(f => f.AddedAt)
            .Select(f => f.IgdbGameId)
            .ToListAsync(cancellationToken);
}
