using Microsoft.EntityFrameworkCore;
using MidnightCommit.Api.Data;

namespace MidnightCommit.Api.Infrastructure.Data;

/// <summary>Database PostgreSQL tramite Entity Framework Core.</summary>
public static class DatabaseSetup
{
    /// <summary>
    /// Registra <see cref="AppDbContext"/> con il provider Npgsql.
    /// La stringa di connessione arriva da <c>ConnectionStrings__Default</c>
    /// (in Docker la imposta docker-compose.yaml).
    /// </summary>
    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Default")));
        return services;
    }

    /// <summary>
    /// Applica le migrazioni mancanti all'avvio, in ogni ambiente (anche nel container in Production):
    /// con una sola istanza del backend è il modo più semplice per tenere lo schema allineato al codice.
    /// </summary>
    public static void MigrateDatabase(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
    }
}
