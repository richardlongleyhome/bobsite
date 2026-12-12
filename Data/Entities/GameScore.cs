using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>
/// A score on the Game page's leaderboard, with the name the player typed. Only scores that made the top 5 when they
/// were played are stored, and only the best few are kept (see <see cref="Services.GameScoreService"/>), so an admin
/// deleting an unsuitable name lets the next best score move up.
/// </summary>
public class GameScore : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    /// <summary>Up to <see cref="Services.GameScoreService.NameMaxLetters"/> letters, cleaned on save. Sized for letters that take two characters.</summary>
    [MaxLength(Services.GameScoreService.NameMaxLetters * 2)]
    public required string Name { get; set; }

    public int Score { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
