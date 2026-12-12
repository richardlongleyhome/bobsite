using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Tenancy;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BobSite.Services;

/// <summary>A leaderboard line, best first.</summary>
public sealed record GameScoreView(int Id, string Name, int Score, DateTime CreatedUtc);

/// <summary>The result of sending a score: the leaderboard now, and where the new score is on it (-1 if it isn't).</summary>
public sealed record GameScoreResult(IReadOnlyList<GameScoreView> Board, int Rank);

/// <summary>
/// The Game page's top-5 leaderboard for the current band. Scoped (one per request).
/// <para>
/// The game runs in the visitor's browser, so a score can't be proved genuine. To keep casual cheating out, a score is only
/// accepted with a round ticket: a signed, single-use note of when the round started (fetched when it starts), sent back at
/// least <see cref="MinRoundSeconds"/> later. Posts are also rate-limited and need the page's antiforgery token, and the
/// admin can delete any line.
/// </para>
/// </summary>
public sealed class GameScoreService(AppDbContext db, ITenantContext tenant, IDataProtectionProvider protection, IMemoryCache cache)
{
    public const int NameMaxLetters = 10;
    public const int BoardSize = 5;

    /// <summary>Scores kept beyond the top 5, so deleting a name lets the next one move up.</summary>
    private const int KeptScores = 20;

    /// <summary>The highest and lowest scores accepted (the game shows a score of up to 4 digits; it can go negative).</summary>
    public const int MaxScore = 9999, MinScore = -9999;

    /// <summary>A round lasts 55 seconds; a ticket sent back sooner can't be from a whole round.</summary>
    private const int MinRoundSeconds = 45;

    /// <summary>A ticket older than this has expired (a round plus plenty of time to type a name).</summary>
    private static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(30);

    /// <summary>Shown when a player leaves the name box empty.</summary>
    public const string NoName = "???";

    private static readonly Lock UsedTicketsLock = new();

    private ITimeLimitedDataProtector Protector =>
        protection.CreateProtector("BobSite.Game.RoundTicket.v1").ToTimeLimitedDataProtector();

    /// <summary>The top 5, best first; equal scores in the order they were made.</summary>
    public async Task<IReadOnlyList<GameScoreView>> GetTopAsync(int count = BoardSize) =>
        await db.GameScores.AsNoTracking()
            .OrderByDescending(s => s.Score).ThenBy(s => s.CreatedUtc).ThenBy(s => s.Id)
            .Take(count)
            .Select(s => new GameScoreView(s.Id, s.Name, s.Score, s.CreatedUtc))
            .ToListAsync();

    /// <summary>A ticket for a round starting now, for this band only.</summary>
    public string IssueTicket()
    {
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var payload = $"{tenant.Current.BandId}|{nonce}|{DateTime.UtcNow.Ticks}";
        return Protector.Protect(payload, TicketLifetime);
    }

    /// <summary>
    /// Adds a score to the leaderboard if it makes the top 5 (a score equal to the 5th doesn't push it off).
    /// Returns null if the ticket isn't valid: forged, for another band, expired, already used, or sent back too soon.
    /// </summary>
    public async Task<GameScoreResult?> AddAsync(string? name, int score, string? ticket)
    {
        if (score is < MinScore or > MaxScore || !UseTicket(ticket)) return null;

        var top = await GetTopAsync();
        if (top.Count >= BoardSize && score <= top[^1].Score)
            return new GameScoreResult(top, -1);

        var row = new GameScore { Name = CleanName(name) ?? NoName, Score = score };
        db.GameScores.Add(row);
        await db.SaveChangesAsync();

        // Keep only the best few; older lines beyond those can never come back onto the board.
        var extra = await db.GameScores
            .OrderByDescending(s => s.Score).ThenBy(s => s.CreatedUtc).ThenBy(s => s.Id)
            .Skip(KeptScores)
            .ToListAsync();
        if (extra.Count > 0)
        {
            db.GameScores.RemoveRange(extra);
            await db.SaveChangesAsync();
        }

        top = await GetTopAsync();
        return new GameScoreResult(top, top.ToList().FindIndex(s => s.Id == row.Id));
    }

    /// <returns>The deleted line, or null if it no longer exists.</returns>
    public async Task<GameScoreView?> DeleteAsync(int id)
    {
        var row = await db.GameScores.FirstOrDefaultAsync(s => s.Id == id);
        if (row is null) return null;
        db.GameScores.Remove(row);
        await db.SaveChangesAsync();
        return new GameScoreView(row.Id, row.Name, row.Score, row.CreatedUtc);
    }

    /// <summary>
    /// The name as it will be shown: at most 10 letters; letters (any language), digits, single spaces and a little punctuation.
    /// Null if nothing is left.
    /// </summary>
    public static string? CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        var sb = new StringBuilder();
        var letters = 0;
        var text = StringInfo.GetTextElementEnumerator(name.Normalize(NormalizationForm.FormC));
        while (text.MoveNext() && letters < NameMaxLetters)
        {
            var element = text.GetTextElement();
            if (char.IsWhiteSpace(element[0]))
            {
                // One space between words, none at the start.
                if (sb.Length == 0 || sb[^1] == ' ') continue;
                sb.Append(' ');
                letters++;
            }
            else if (IsAllowed(element))
            {
                sb.Append(element);
                letters++;
            }
        }

        var cleaned = sb.ToString().TrimEnd();
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static bool IsAllowed(string element)
    {
        if ("-'.!?_&".Contains(element)) return true;
        return CharUnicodeInfo.GetUnicodeCategory(element, 0) is
            UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.DecimalDigitNumber;
    }

    private bool UseTicket(string? ticket)
    {
        if (string.IsNullOrEmpty(ticket) || ticket.Length > 1000) return false;

        string payload;
        try
        {
            payload = Protector.Unprotect(ticket);
        }
        catch (CryptographicException)
        {
            return false; // forged, damaged or expired
        }

        var parts = payload.Split('|');
        if (parts.Length != 3
            || parts[0] != tenant.Current.BandId.ToString(CultureInfo.InvariantCulture)
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var startTicks))
            return false;

        var elapsed = DateTime.UtcNow - new DateTime(startTicks, DateTimeKind.Utc);
        if (elapsed < TimeSpan.FromSeconds(MinRoundSeconds)) return false;

        // Each ticket counts once. Remembered for as long as it could still be valid.
        lock (UsedTicketsLock)
        {
            var key = "game-ticket:" + parts[1];
            if (cache.TryGetValue(key, out _)) return false;
            cache.Set(key, true, TicketLifetime);
        }
        return true;
    }
}
