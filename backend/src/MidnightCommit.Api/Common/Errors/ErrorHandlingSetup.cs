namespace MidnightCommit.Api.Common.Errors;

/// <summary>Errori uniformi in formato Problem Details (RFC 9457, application/problem+json).</summary>
public static class ErrorHandlingSetup
{
    /// <summary>
    /// - <c>AddProblemDetails</c>: il formato standard per tutti gli errori;
    /// - <see cref="IgdbExceptionHandler"/>: IGDB non raggiungibile → 503 con Retry-After.
    /// </summary>
    public static IServiceCollection AddErrorHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<IgdbExceptionHandler>();
        return services;
    }
}
