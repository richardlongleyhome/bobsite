using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services.Translation;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services.Entries;

/// <summary>What the entry editor posts back: the structure, every language's text, and the dates.</summary>
public sealed class EntrySubmission
{
    public EntryLayout Layout { get; set; } = new();

    /// <summary>culture → (text item id → HTML). Sanitised here before saving.</summary>
    public Dictionary<string, Dictionary<string, string>> Texts { get; set; } = [];

    public DateOnly? PostedDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
}

/// <summary>Saving, ordering, deleting and translating page entries. All input is validated and sanitised here.</summary>
public sealed class EntryAdminService(
    AppDbContext db,
    ITenantContext tenant,
    ContentSanitizer sanitizer,
    ITranslationService translator)
{
    public async Task<EntrySortMode> GetSortModeAsync(PageDefinition page)
    {
        if (page.FixedSort) return page.DefaultSort;
        var settings = await db.SitePages.AsNoTracking().FirstOrDefaultAsync(p => p.PageKey == page.Key);
        return settings?.EntrySort ?? page.DefaultSort;
    }

    public async Task SetSortModeAsync(PageDefinition page, EntrySortMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        if (page.FixedSort) throw new InvalidOperationException("This page's order is fixed.");
        var settings = await db.SitePages.FirstOrDefaultAsync(p => p.PageKey == page.Key)
                       ?? throw new InvalidOperationException("Page settings are missing.");

        // Switching to manual keeps the order the visitor currently sees.
        if (mode == EntrySortMode.Manual && (settings.EntrySort ?? page.DefaultSort) != EntrySortMode.Manual)
        {
            var entries = await db.PageEntries.Where(e => e.PageKey == page.Key).ToListAsync();
            var i = 0;
            foreach (var e in EntrySorting.Sort(entries, settings.EntrySort ?? page.DefaultSort)) e.SortOrder = i++;
        }

        settings.EntrySort = mode;
        await db.SaveChangesAsync();
    }

    /// <summary>The page's own default font, or null when it uses the band's (Settings).</summary>
    public async Task<string?> GetPageFontAsync(PageDefinition page) =>
        (await db.SitePages.AsNoTracking().FirstOrDefaultAsync(p => p.PageKey == page.Key))?.DefaultFont;

    /// <param name="font">One of <see cref="TextStyles.Fonts"/>, or null/empty to use the band's default font.</param>
    public async Task SetPageFontAsync(PageDefinition page, string? font)
    {
        var settings = await db.SitePages.FirstOrDefaultAsync(p => p.PageKey == page.Key)
                       ?? throw new InvalidOperationException("Page settings are missing.");
        settings.DefaultFont = string.IsNullOrEmpty(font) ? null
            : TextStyles.MatchFont(font) ?? throw new ArgumentException("Unknown font.", nameof(font));
        await db.SaveChangesAsync();
    }

    /// <summary>Entries shown by other pages according to their date: Live Shows → Upcoming/Past.</summary>
    public static bool IsGigList(PageDefinition page) => SiteMap.ShowingEntriesOf(page.Key).Any();

    public Task<PageEntry?> FindAsync(string pageKey, int id) =>
        db.PageEntries.Include(e => e.Texts).FirstOrDefaultAsync(e => e.Id == id && e.PageKey == pageKey);

    /// <summary>The id of the page's first entry, or null if it has none (for pages with one permanent entry).</summary>
    public Task<int?> FirstIdAsync(string pageKey) =>
        db.PageEntries.Where(e => e.PageKey == pageKey).OrderBy(e => e.SortOrder).ThenBy(e => e.Id).Select(e => (int?)e.Id).FirstOrDefaultAsync();

    /// <summary>Creates (when <paramref name="entry"/> is null) or updates an entry. Returns the entry, or an error message.</summary>
    public async Task<(PageEntry? Entry, string? Error)> SaveAsync(PageDefinition page, PageEntry? entry, EntrySubmission input)
    {
        var layout = input.Layout;
        var referenced = layout.MediaFileNames.ToList();
        var known = (await db.MediaFiles.Where(m => referenced.Contains(m.FileName)).Select(m => m.FileName).ToListAsync()).ToHashSet();

        if (EntryJson.Validate(layout, known.Contains) is { } error) return (null, error);
        if (entry is null && page.SingleEntry && await FirstIdAsync(page.Key) is not null)
            return (null, "This page has one entry, which already exists. Go back to the page and edit it there.");
        if (IsGigList(page))
        {
            // A gig's date decides whether it is Upcoming or Past, so it must have one. (Past gigs can be entered too.)
            if (input.ExpiryDate is null) return (null, "Enter the date of the gig (or the last date of the tour).");
        }
        else if (input.ExpiryDate is { } exp && input.PostedDate is { } posted && exp < posted)
        {
            return (null, "The expiry date is before the posted date.");
        }

        var now = DateTime.UtcNow;
        if (entry is null)
        {
            // New entries go first in the manual order, so they appear at the top of the page.
            var first = await db.PageEntries.Where(e => e.PageKey == page.Key).MinAsync(e => (int?)e.SortOrder) ?? 1;
            entry = new PageEntry { PageKey = page.Key, SortOrder = first - 1, CreatedUtc = now };
            db.PageEntries.Add(entry);
        }

        var layoutJson = EntryJson.Serialize(layout);
        var postedDate = input.PostedDate ?? (entry.Id == 0 ? EntrySorting.Today : entry.PostedDate);
        if (entry.LayoutJson != layoutJson || entry.PostedDate != postedDate || entry.ExpiryDate != input.ExpiryDate || entry.Id == 0)
        {
            entry.LayoutJson = layoutJson;
            entry.PostedDate = postedDate;
            entry.ExpiryDate = input.ExpiryDate;
            entry.UpdatedUtc = now;
        }

        var textIds = layout.TextItemIds.ToList();
        var headingIds = layout.HeadingItemIds.ToList();
        foreach (var culture in tenant.Current.Cultures)
        {
            input.Texts.TryGetValue(culture, out var submitted);
            var clean = new Dictionary<string, string>();
            foreach (var id in textIds)
            {
                var html = submitted?.GetValueOrDefault(id) ?? "";
                if (html.Length > EntryJson.MaxTextItemLength) return (null, "A text item is too long.");
                clean[id] = sanitizer.Sanitize(html);
            }
            // Gallery headings are plain text (encoded when shown).
            foreach (var id in headingIds)
                clean[id] = ContentSanitizer.CleanText(submitted?.GetValueOrDefault(id), EntryJson.MaxHeadingLength);

            var row = entry.Texts.FirstOrDefault(t => t.Culture == culture);
            if (row is null && clean.Values.All(v => v.Length == 0)) continue;

            var json = EntryJson.Serialize(clean);
            if (row is null)
            {
                entry.Texts.Add(new PageEntryText { Culture = culture, ContentJson = json, UpdatedUtc = now });
            }
            else if (row.ContentJson != json)
            {
                row.ContentJson = json;
                row.IsMachineTranslated = false; // a person has edited it
                row.UpdatedUtc = now;
            }
        }

        await db.SaveChangesAsync();
        return (entry, null);
    }

    /// <summary>Machine-translates an entry's text from the default language into the given languages (or all others).</summary>
    public async Task<int> TranslateAsync(PageEntry entry, IEnumerable<string>? targetCultures, CancellationToken ct)
    {
        var source = tenant.Current.DefaultCulture;
        var layout = EntryJson.DeserializeLayout(entry.LayoutJson);
        var srcTexts = EntryJson.DeserializeTexts(entry.Texts.FirstOrDefault(t => t.Culture == source)?.ContentJson);

        var ids = layout.TextItemIds.Where(id => srcTexts.GetValueOrDefault(id, "").Length > 0).ToList();
        var headingIds = layout.HeadingItemIds.Where(id => srcTexts.GetValueOrDefault(id, "").Length > 0).ToList();
        if (ids.Count == 0 && headingIds.Count == 0) throw new TranslationFailedException("Add some text in the default language before translating.");

        var others = tenant.Current.Cultures.Where(c => c != source);
        var targets = targetCultures is null ? others.ToList() : others.Intersect(targetCultures).ToList();
        var now = DateTime.UtcNow;

        foreach (var culture in targets)
        {
            var map = layout.TextItemIds.Concat(layout.HeadingItemIds).ToDictionary(id => id, _ => "");
            if (ids.Count > 0)
            {
                var translated = await translator.TranslateAsync(ids.Select(id => srcTexts[id]).ToList(), source, culture, TextFormat.Html, ct);
                for (var i = 0; i < ids.Count; i++)
                    map[ids[i]] = sanitizer.Sanitize(i < translated.Count ? translated[i] : ""); // never trust external output either
            }
            if (headingIds.Count > 0)
            {
                var translated = await translator.TranslateAsync(headingIds.Select(id => srcTexts[id]).ToList(), source, culture, TextFormat.Plain, ct);
                for (var i = 0; i < headingIds.Count; i++)
                    map[headingIds[i]] = ContentSanitizer.CleanText(i < translated.Count ? translated[i] : "", EntryJson.MaxHeadingLength);
            }

            var row = entry.Texts.FirstOrDefault(t => t.Culture == culture);
            if (row is null)
            {
                row = new PageEntryText { Culture = culture };
                entry.Texts.Add(row);
            }
            row.ContentJson = EntryJson.Serialize(map);
            row.IsMachineTranslated = true;
            row.UpdatedUtc = now;
        }

        await db.SaveChangesAsync(ct);
        return targets.Count;
    }

    /// <summary>Moves an entry one place up (-1) or down (+1) in the manual order.</summary>
    public async Task<bool> MoveAsync(string pageKey, int id, int direction)
    {
        var entries = await db.PageEntries.Where(e => e.PageKey == pageKey).OrderBy(e => e.SortOrder).ThenBy(e => e.Id).ToListAsync();
        var index = entries.FindIndex(e => e.Id == id);
        var target = index + Math.Sign(direction);
        if (index < 0 || target < 0 || target >= entries.Count) return false;

        (entries[index], entries[target]) = (entries[target], entries[index]);
        for (var i = 0; i < entries.Count; i++) entries[i].SortOrder = i;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(string pageKey, int id)
    {
        var entry = await db.PageEntries.FirstOrDefaultAsync(e => e.Id == id && e.PageKey == pageKey);
        if (entry is null) return false;
        db.PageEntries.Remove(entry); // texts are deleted with it; pictures are kept for reuse
        await db.SaveChangesAsync();
        return true;
    }
}
