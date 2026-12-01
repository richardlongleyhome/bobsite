using System.Security.Cryptography;
using System.Text;
using BobSite.Data;
using BobSite.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services;

/// <summary>
/// Single-use registration invites. The code in the link is 256 bits of randomness;
/// only its SHA-256 hash is stored, so a database leak does not reveal usable links.
/// </summary>
public sealed class InviteService(AppDbContext db)
{
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(7);

    /// <summary>Creates an invite and returns the plain code. It cannot be retrieved again.</summary>
    public async Task<(RegistrationInvite Invite, string Code)> CreateAsync(int bandId, string? email, TimeSpan? lifetime, string? createdByUserId)
    {
        var code = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var invite = new RegistrationInvite
        {
            BandId = bandId,
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            CodeHash = Hash(code),
            ExpiresUtc = DateTime.UtcNow + (lifetime ?? DefaultLifetime),
            CreatedByUserId = createdByUserId,
        };
        db.RegistrationInvites.Add(invite);
        await db.SaveChangesAsync();
        return (invite, code);
    }

    /// <summary>Finds a usable invite for the current band (band query filter applies).</summary>
    public async Task<RegistrationInvite?> FindUsableAsync(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 100) return null;
        var hash = Hash(code);
        var invite = await db.RegistrationInvites.FirstOrDefaultAsync(i => i.CodeHash == hash);
        return invite is not null && invite.IsUsable(DateTime.UtcNow) ? invite : null;
    }

    public static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
