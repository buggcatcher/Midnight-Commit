using IGDB;

namespace MidnightCommit.Api.Infrastructure.Igdb;

/// <summary>
/// Costruisce gli URL assoluti delle immagini IGDB a partire dall'image_id.
/// <see cref="ImageHelper"/> restituisce URL "protocol-relative" (//images.igdb.com/...):
/// qui forziamo https, così il frontend riceve un URL pronto all'uso.
/// </summary>
public static class IgdbImages
{
    public static string? Url(string? imageId, ImageSize size, bool retina = false) =>
        string.IsNullOrWhiteSpace(imageId) ? null : "https:" + ImageHelper.GetImageUrl(imageId, size, retina);
}
