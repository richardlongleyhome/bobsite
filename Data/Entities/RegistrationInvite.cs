using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>
/// A single-use registration link. Only a SHA-256 hash of the code is stored,
/// so the link cannot be recovered from the database.
/// </summary>
public class RegistrationInvite : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    /// <summary>Optional: if set, the registration must use this email address.</summary>
    [MaxLength(256)]
    public string? Email { get; set; }

    /// <summary>Hex SHA-256 of the invite code.</summary>
    [MaxLength(64)]
    public required string CodeHash { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresUtc { get; set; }
    public DateTime? UsedUtc { get; set; }

    [MaxLength(450)]
    public string? UsedByUserId { get; set; }

    [MaxLength(450)]
    public string? CreatedByUserId { get; set; }

    public bool IsUsable(DateTime nowUtc) => UsedUtc is null && ExpiresUtc > nowUtc;
}
