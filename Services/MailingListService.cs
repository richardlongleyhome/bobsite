using System.Globalization;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Site;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services;

/// <summary>A page visitors can ask to hear about, with its title in the visitor's language.</summary>
public sealed record SubscribeTopic(string Key, string Title);

public sealed record SubscriberView(int Id, string Email, string Culture, DateTime SubscribedUtc, bool Confirmed, IReadOnlyList<string> PageKeys);

/// <summary>The band's mailing list: public sign-ups and the admin list. Scoped (one per request).</summary>
public sealed class MailingListService(AppDbContext db, SiteContentService siteContent, ILogger<MailingListService> logger)
{
    public const int EmailMaxLength = 256;

    /// <summary>
    /// The pages that can be subscribed to: every switched-on page that has its own entries and is marked
    /// Subscribable in the site map (so not Home, Contact or Subscribe), in menu order. The Live Shows group counts once, for all gigs.
    /// </summary>
    public async Task<IReadOnlyList<SubscribeTopic>> GetTopicsAsync()
    {
        var menu = await siteContent.GetMenuAsync();
        return menu
            .SelectMany(m => m.Children.Count > 0 && !m.ChildrenAsToggle ? m.Children : [m])
            .Where(m => IsTopic(m.Key))
            .Select(m => new SubscribeTopic(m.Key, m.Title))
            .ToList();
    }

    private static bool IsTopic(string key) =>
        SiteMap.TryGet(key, out var def) && def.HasEntries && def.Subscribable;

    /// <summary>
    /// Adds the address to the list for the chosen pages. Only pages that are currently topics are kept,
    /// whatever was posted. If the address is already on the list, the new pages are added to its existing
    /// ones, and nothing is removed: without a confirmed address, a stranger who types someone else's email
    /// mustn't be able to change or reveal that person's choices. Removing pages will come with the
    /// unsubscribe link in the emails.
    /// </summary>
    /// <returns>False if none of the chosen pages can be subscribed to.</returns>
    public async Task<bool> SubscribeAsync(string email, IEnumerable<string> pageKeys)
    {
        var allowed = (await GetTopicsAsync()).Select(t => t.Key).ToHashSet();
        var chosen = pageKeys.Where(allowed.Contains).Distinct().ToList();
        if (chosen.Count == 0) return false;

        email = email.Trim();
        var normalized = email.ToLowerInvariant();

        var subscriber = await db.Subscribers.Include(s => s.Pages).FirstOrDefaultAsync(s => s.NormalizedEmail == normalized);
        if (subscriber is null)
        {
            subscriber = new Subscriber
            {
                Email = email,
                NormalizedEmail = normalized,
                Culture = CultureInfo.CurrentUICulture.Name,
            };
            db.Subscribers.Add(subscriber);
        }

        foreach (var key in chosen.Where(k => subscriber.Pages.All(p => p.PageKey != k)))
            subscriber.Pages.Add(new SubscriberPage { PageKey = key });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Two sign-ups for the same address at the same moment: the other one won, which is fine.
            logger.LogInformation(ex, "Concurrent mailing list sign-up for the same address.");
        }
        return true;
    }

    public async Task<IReadOnlyList<SubscriberView>> GetAllAsync()
    {
        var rows = await db.Subscribers.AsNoTracking()
            .OrderByDescending(s => s.SubscribedUtc)
            .Select(s => new { s.Id, s.Email, s.Culture, s.SubscribedUtc, s.ConfirmedUtc, Keys = s.Pages.Select(p => p.PageKey).ToList() })
            .ToListAsync();
        return rows.Select(s => new SubscriberView(s.Id, s.Email, s.Culture, s.SubscribedUtc, s.ConfirmedUtc is not null, s.Keys)).ToList();
    }

    /// <returns>The removed address, or null if there was no such subscriber in this band.</returns>
    public async Task<string?> DeleteAsync(int id)
    {
        // The band query filter means another band's subscriber is never found here.
        var subscriber = await db.Subscribers.FirstOrDefaultAsync(s => s.Id == id);
        if (subscriber is null) return null;
        db.Subscribers.Remove(subscriber);
        await db.SaveChangesAsync();
        return subscriber.Email;
    }
}
