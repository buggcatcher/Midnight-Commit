using System.ComponentModel.DataAnnotations;

namespace MidnightCommit.Api.Infrastructure.Igdb;

/// <summary>
/// Configurazione dell'integrazione IGDB (sezione "Igdb").
/// I valori sensibili arrivano dalle variabili d'ambiente, in sviluppo tramite il file
/// backend/.env (modello: backend/.env.template). Il doppio underscore separa le sezioni:
/// Igdb__ClientId corrisponde a Igdb:ClientId.
/// </summary>
public sealed class IgdbOptions
{
    public const string SectionName = "Igdb";

    /// <summary>Client ID dell'applicazione registrata sulla Twitch Developer Console.</summary>
    [Required(AllowEmptyStrings = false,
        ErrorMessage = "Igdb__ClientId mancante: impostalo in backend/.env (vedi .env.template) o come variabile d'ambiente.")]
    public string ClientId { get; set; } = string.Empty;

    /// <summary>Client Secret dell'applicazione Twitch. Usato solo lato server.</summary>
    [Required(AllowEmptyStrings = false,
        ErrorMessage = "Igdb__ClientSecret mancante: impostalo in backend/.env (vedi .env.template) o come variabile d'ambiente.")]
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>
    /// Id del tipo di popolarità usato per la lista "popolari"
    /// (endpoint IGDB <c>popularity_types</c>; 1 = visite su IGDB).
    /// </summary>
    [Range(1, int.MaxValue)]
    public int PopularityTypeId { get; set; } = 1;
}
