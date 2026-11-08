namespace MidnightCommit.Api.Infrastructure.Igdb;

/// <summary>
/// IGDB non ha risposto correttamente (rete, rate limit esaurito, errore 5xx, credenziali errate).
/// Viene tradotta in una risposta HTTP 503 dal gestore globale degli errori.
/// </summary>
public sealed class IgdbUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
