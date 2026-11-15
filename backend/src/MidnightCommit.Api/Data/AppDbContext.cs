using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MidnightCommit.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<User, int>(options)
{
    // Users NON va ridichiarato: c'è già nella classe base.
    // Rinominato: ExternalLogins esiste già in IdentityUserContext (per un altro tipo).
    public DbSet<UserLogin> ExternalLogins => Set<UserLogin>();
    public DbSet<Favorite> Favorites => Set<Favorite>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);   // deve venire per primo: crea le tabelle di Identity

        // Tabella degli utenti: AspNetUsers diventa "Users", come prima
        b.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.Property(u => u.DisplayName).HasMaxLength(50);
            e.Property(u => u.AvatarUrl).HasMaxLength(512);
            // Niente indici su UserName/Email: Identity ha i suoi su
            // NormalizedUserName e NormalizedEmail.
        });

        b.Entity<UserLogin>(e =>
        {
            e.ToTable("ExternalLogins");
            e.HasKey(l => new { l.Provider, l.ProviderKey });  // un account esterno → un solo utente
            e.Property(l => l.Provider).HasMaxLength(32);
            e.Property(l => l.ProviderKey).HasMaxLength(128);
            e.HasOne(l => l.User)
             .WithMany(u => u.Logins)
             .HasForeignKey(l => l.UserId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Favorite>(e =>
        {
            e.HasKey(f => new { f.UserId, f.IgdbGameId });
            e.HasOne(f => f.User)
             .WithMany(u => u.Favorites)
             .HasForeignKey(f => f.UserId)
             .OnDelete(DeleteBehavior.Cascade);
        });
    }
}