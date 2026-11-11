namespace MidnightCommit.Api.Data;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Favorite> Favorites { get; set; } = new();
}

public class Favorite
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public long IgdbGameId { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}