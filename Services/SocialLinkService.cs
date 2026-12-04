using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Site;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services;

/// <param name="Url">The band's page, or null if none is set (the icon then links to the home page).</param>
public sealed record SocialLinkView(SocialPlatform Platform, string? Url);

/// <summary>One platform's settings in the admin form.</summary>
public sealed class SocialLinkInput
{
    public string Platform { get; set; } = "";
    public string? Url { get; set; }
    public bool Show { get; set; }
}

/// <summary>The band's social media icons, shown in the footer of every page.</summary>
public sealed class SocialLinkService(AppDbContext db)
{
    public const int UrlMaxLength = 1000;

    /// <summary>The icons set to show, in the platforms' display order.</summary>
    public async Task<IReadOnlyList<SocialLinkView>> GetVisibleAsync()
    {
        var rows = await db.SocialLinks.AsNoTracking().Where(l => l.IsVisible).ToDictionaryAsync(l => l.Platform);
        return SocialPlatforms.All
            .Where(p => rows.ContainsKey(p.Key))
            .Select(p => rows[p.Key].Url is { } url && p.Accepts(url) ? new SocialLinkView(p, url) : new SocialLinkView(p, null))
            .ToList();
    }

    /// <summary>Every platform with its current settings, for the admin form.</summary>
    public async Task<List<SocialLinkInput>> GetAllForEditAsync()
    {
        var rows = await db.SocialLinks.AsNoTracking().ToDictionaryAsync(l => l.Platform);
        return SocialPlatforms.All.Select(p => new SocialLinkInput
        {
            Platform = p.Key,
            Url = rows.GetValueOrDefault(p.Key)?.Url ?? "",
            Show = rows.GetValueOrDefault(p.Key)?.IsVisible ?? false,
        }).ToList();
    }

    /// <summary>
    /// Saves the submitted settings. Returns an error per platform whose address isn't accepted;
    /// nothing is saved if there are any. Platforms missing from the submission are left as they are.
    /// </summary>
    public async Task<Dictionary<string, string>> SaveAsync(IEnumerable<SocialLinkInput> submitted)
    {
        var errors = new Dictionary<string, string>();
        var clean = new Dictionary<string, (string? Url, bool Show)>();
        foreach (var input in submitted)
        {
            if (!SocialPlatforms.TryGet(input.Platform, out var platform) || clean.ContainsKey(platform.Key)) continue;
            var url = input.Url?.Trim() ?? "";
            if (url.Length > UrlMaxLength) errors[platform.Key] = "That address is too long.";
            else if (url.Length > 0 && !platform.Accepts(url))
                errors[platform.Key] = $"Enter the full address of your {platform.Name} page, starting with https:// (e.g. {platform.Placeholder}).";
            clean[platform.Key] = (url.Length == 0 ? null : url, input.Show);
        }
        if (errors.Count > 0) return errors;

        var existing = await db.SocialLinks.ToDictionaryAsync(l => l.Platform);
        foreach (var (key, (url, show)) in clean)
        {
            existing.TryGetValue(key, out var row);
            if (url is null && !show)
            {
                if (row is not null) db.SocialLinks.Remove(row);
            }
            else if (row is null) db.SocialLinks.Add(new SocialLink { Platform = key, Url = url, IsVisible = show });
            else
            {
                row.Url = url;
                row.IsVisible = show;
            }
        }
        await db.SaveChangesAsync();
        return errors;
    }
}
