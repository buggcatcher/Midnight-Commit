using Microsoft.EntityFrameworkCore;

namespace MidnightCommit.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserLogin> UserLogins => Set<UserLogin>();
    public DbSet<Favorite> Favorites => Set<Favorite>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.Property(u => u.Username).HasMaxLength(50);
            e.Property(u => u.DisplayName).HasMaxLength(50);
            e.Property(u => u.Email).HasMaxLength(255);
            e.Property(u => u.AvatarUrl).HasMaxLength(512);
            // PostgreSQL ammette più NULL in un indice univoco: gli utenti senza email non collidono.
            e.HasIndex(u => u.Email).IsUnique();
            e.HasIndex(u => u.Username).IsUnique();
        });

        b.Entity<UserLogin>(e =>
        {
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
            e.HasKey(f => new { f.UserId, f.IgdbGameId });   // composite key: one row per user+game
            e.HasOne(f => f.User)
             .WithMany(u => u.Favorites)
             .HasForeignKey(f => f.UserId)
             .OnDelete(DeleteBehavior.Cascade);              // deleting a user deletes their favorites
        });
    }
}
