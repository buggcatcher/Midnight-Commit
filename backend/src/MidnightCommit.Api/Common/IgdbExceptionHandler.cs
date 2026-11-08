using MidnightCommit.Api.Infrastructure.Igdb;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace MidnightCommit.Api.Common;

/// <summary>
/// Gestore globale: trasforma <see cref="IgdbUnavailableException"/> in 503 Service Unavailable
/// (Problem Details). Il client sa così che il problema è temporaneo e lato server,
/// e non riceve dettagli interni (stack trace, query, credenziali).
/// </summary>
internal sealed class IgdbExceptionHandler(IProblemDetailsService problemDetails, IHostEnvironment environment)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not IgdbUnavailableException)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = "5";

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Catalogo temporaneamente non disponibile",
                // In sviluppo il dettaglio aiuta la diagnosi (es. credenziali errate);
                // in produzione resta generico: i dettagli sono solo nei log del server.
                Detail = environment.IsDevelopment()
                    ? exception.Message
                    : "Il servizio dei dati sui giochi non è al momento raggiungibile. Riprovare tra poco.",
            },
        });
    }
}
