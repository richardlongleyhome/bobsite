using System.Globalization;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services.Entries;
using BobSite.Services.Media;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services;

public sealed record PageView(string Key, string Title, string Culture);

public sealed record EntryView(int Id, DateOnly PostedDate, DateOnly? ExpiryDate, IReadOnlyList<RowView> Rows);

public sealed record RowView(RowFormat Format, IReadOnlyList<ItemView> Items);

/// <param name="Html">Text items: sanitised HTML in the visitor's language (falling back to the default language).</param>
/// <param name="Photos">Gallery items: the photos, in order.</param>
/// <param name="Heading">Gallery items in a one-item row: the heading (plain text) in the visitor's language; empty for none.</param>
/// <param name="Align">Gallery heading alignment: "left", "center" or "right".</param>
/// <param name="HeadingStyle">Gallery heading colour/font/size as a style attribute (values from the allow-lists); null for none.</param>
/// <param name="Videos">Video items: the YouTube videos, in order. Heading, Align and HeadingStyle work as for galleries.</param>
public sealed record ItemView(ItemType Type, string Html, string? ImageUrl, int? Width, int? Height, string Alt, string? Link,
    IReadOnlyList<PhotoView>? Photos = null, string Heading = "", string Align = "center", string? HeadingStyle = null,
    IReadOnlyList<VideoView>? Videos = null);

public sealed record PhotoView(string Url, string ThumbUrl, int? Width, int? Height, string Alt);

/// <summary>A YouTube video: its id (checked on save: 11 letters, digits, - or _) and optional title.</summary>
public sealed record VideoView(string YouTubeId, string Title)
{
    public string ThumbnailUrl => $"https://i.ytimg.com/vi/{YouTubeId}/hqdefault.jpg";
    public string WatchUrl => $"https://www.youtube.com/watch?v={YouTubeId}";
    /// <summary>The privacy-enhanced player: YouTube sets no cookies until the video is played.</summary>
    public string EmbedUrl => $"https://www.youtube-nocookie.com/embed/{YouTubeId}?autoplay=1&rel=0";
}

/// <param name="ShowPostedDate">Whether each entry shows its posted date (pages sorted by posted date, such as News).</param>
/// <param name="Font">Font stack for text with no font of its own (the page's, else the band's); null = the site's standard font.</param>
public sealed record EntryListView(IReadOnlyList<EntryView> Entries, bool ShowPostedDate, string? Font = null);

/// <param name="ChildrenAsToggle">Show as one menu link; the children are a toggle on the page itself (Live Shows).</param>
/// <param name="ChildrenOnPage">Show as one menu link, with no dropdown: the children are a toggle or tiles on the page itself (Live Shows, Shop).</param>
public sealed record MenuItem(string Key, string Title, string RazorPage, IReadOnlyList<MenuItem> Children, bool ChildrenAsToggle = false, bool ChildrenOnPage = false);

public sealed record ShopLinkView(int Id, string Label, string Description, string Url);

/// <summary>
/// Reads public-facing content for the current band, in the visitor's language,
/// falling back to the band's default language. Scoped (one per request).
/// </summary>
public sealed class SiteContentService(AppDbContext db, ITenantContext tenant, ILogger<SiteContentService> logger)
{
    private Dictionary<string, SitePage>? _pages;
    private Dictionary<string, string>? _titles;

    private static string CurrentCulture => CultureInfo.CurrentUICulture.Name;

    /// <summary>True if the page and (for sub-pages) its parent group are switched on.</summary>
    public async Task<bool> IsEnabledAsync(string key)
    {
        var pages = await GetPagesAsync();
        var def = SiteMap.Get(key);
        if (!IsOn(def, pages)) return false;
        return def.ParentKey is null || await IsEnabledAsync(def.ParentKey);
    }

    public async Task<PageView> GetPageAsync(string key)
    {
        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;

        var rows = await db.PageContents.AsNoTracking()
            .Where(c => c.PageKey == key && (c.Culture == culture || c.Culture == fallback))
            .ToListAsync();

        var row = rows.FirstOrDefault(r => r.Culture == culture && r.Title.Length > 0)
                  ?? rows.FirstOrDefault(r => r.Culture == fallback);

        return new PageView(
            key,
            row is { Title.Length: > 0 } ? row.Title : SiteMap.Get(key).DefaultTitle,
            row?.Culture ?? fallback);
    }

    /// <summary>A page's fixed wording (form labels, buttons, messages) in the visitor's language. See <see cref="Wordings"/>.</summary>
    public async Task<WordingView> GetWordingAsync(string key)
    {
        var items = Wordings.For(key);
        if (items.Count == 0) return new WordingView(new Dictionary<string, string>());

        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;
        var rows = await db.PageWordings.AsNoTracking()
            .Where(w => w.PageKey == key && (w.Culture == culture || w.Culture == fallback))
            .ToListAsync();
        var local = Wordings.Read(rows.FirstOrDefault(r => r.Culture == culture)?.TextsJson);
        var source = Wordings.Read(rows.FirstOrDefault(r => r.Culture == fallback)?.TextsJson);

        // Per string: this language's wording, otherwise the default language's, otherwise the built-in English.
        return new WordingView(items.ToDictionary(i => i.Key, i =>
            local.GetValueOrDefault(i.Key) is { Length: > 0 } l ? l
            : source.GetValueOrDefault(i.Key) is { Length: > 0 } s ? s
            : i.Default));
    }

    /// <summary>
    /// The entries a page shows, sorted, in the visitor's language. Expired entries are hidden,
    /// except on a page that lists only expired ones (Past shows).
    /// </summary>
    public async Task<EntryListView> GetEntriesAsync(PageDefinition page)
    {
        if (page.EntryListKey is not { } listKey) return new EntryListView([], false);

        var pages = await GetPagesAsync();
        // A view of another page's entries (Upcoming/Past) has its own fixed order; otherwise the band's choice.
        var listDef = SiteMap.Get(listKey);
        var sort = page.EntriesFrom is not null || listDef.FixedSort
            ? page.DefaultSort
            : (pages.TryGetValue(listKey, out var settings) ? settings.EntrySort : null) ?? listDef.DefaultSort;

        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;
        var today = EntrySorting.Today;

        var entries = await db.PageEntries.AsNoTracking()
            .Where(e => e.PageKey == listKey)
            .Select(e => new PageEntry
            {
                Id = e.Id,
                BandId = e.BandId,
                PageKey = e.PageKey,
                SortOrder = e.SortOrder,
                PostedDate = e.PostedDate,
                ExpiryDate = e.ExpiryDate,
                LayoutJson = e.LayoutJson,
                Texts = e.Texts.Where(t => t.Culture == culture || t.Culture == fallback).ToList(),
            })
            .ToListAsync();

        var visible = entries.Where(e => e.IsExpired(today) == page.ShowsExpired);

        var views = EntrySorting.Sort(visible, sort).Select(e =>
        {
            // Visitors see a damaged entry as empty (or partly empty); log it so it can be repaired.
            if (!EntryJson.IsReadable(e))
                logger.LogError("Entry {EntryId} on page {PageKey} (band {BandId}) has saved data that can't be read.", e.Id, e.PageKey, e.BandId);

            var local = EntryJson.DeserializeTexts(e.Texts.FirstOrDefault(t => t.Culture == culture)?.ContentJson);
            var source = culture == fallback ? local : EntryJson.DeserializeTexts(e.Texts.FirstOrDefault(t => t.Culture == fallback)?.ContentJson);

            // Per item: this language's text if there is any, otherwise the default language's.
            string TextFor(string id) =>
                local.TryGetValue(id, out var t) && t.Length > 0 ? t : source.GetValueOrDefault(id, "");

            var layout = EntryJson.DeserializeLayout(e.LayoutJson);
            var rows = layout.Rows.Select(r => new RowView(r.Format, r.Items.Select(i => i.Type switch
            {
                ItemType.Text => new ItemView(ItemType.Text, TextFor(i.Id), null, null, null, "", null),
                ItemType.Image when i.Image is not null => new ItemView(ItemType.Image, "", MediaService.UrlFor(i.Image), i.Width, i.Height, i.Alt ?? "", i.Link),
                ItemType.Gallery when i.Photos is { Count: > 0 } => new ItemView(ItemType.Gallery, "", null, null, null, "", null,
                    i.Photos.Select(p => new PhotoView(MediaService.UrlFor(p.Image), MediaService.UrlFor(p.Thumb), p.Width, p.Height, p.Alt ?? "")).ToList(),
                    r.Format == RowFormat.One ? TextFor(i.Id) : "",
                    i.Align ?? "center", HeadingStyleOf(i)),
                ItemType.Videos when i.Videos is { Count: > 0 } => new ItemView(ItemType.Videos, "", null, null, null, "", null, null,
                    r.Format == RowFormat.One ? TextFor(i.Id) : "",
                    i.Align ?? "center", HeadingStyleOf(i),
                    i.Videos.Where(v => EntryJson.IsYouTubeId(v.YouTubeId)).Select(v => new VideoView(v.YouTubeId, v.Title ?? "")).ToList()),
                _ => new ItemView(ItemType.Empty, "", null, null, null, "", null),
            }).ToList())).ToList();

            return new EntryView(e.Id, e.PostedDate, e.ExpiryDate, rows);
        }).ToList();

        var font = (pages.TryGetValue(listKey, out var listSettings) ? listSettings.DefaultFont : null) ?? tenant.Current.DefaultFont;
        return new EntryListView(views, sort.UsesPostedDate(), font);
    }

    public async Task<string> GetTitleAsync(string key)
    {
        var titles = await GetTitlesAsync();
        return titles.TryGetValue(key, out var t) ? t : SiteMap.Get(key).DefaultTitle;
    }

    /// <summary>The enabled pages as a menu tree, ordered, with translated titles.</summary>
    public async Task<IReadOnlyList<MenuItem>> GetMenuAsync()
    {
        var pages = await GetPagesAsync();
        var titles = await GetTitlesAsync();

        int Order(PageDefinition d) => pages.TryGetValue(d.Key, out var p) ? p.SortOrder : d.DefaultOrder;
        bool Enabled(PageDefinition d) => IsOn(d, pages);
        string Title(PageDefinition d) => titles.TryGetValue(d.Key, out var t) ? t : d.DefaultTitle;

        var menu = new List<MenuItem>();
        foreach (var def in SiteMap.All.Where(d => d.ParentKey is null && Enabled(d)).OrderBy(Order))
        {
            var children = SiteMap.ChildrenOf(def.Key)
                .Where(Enabled)
                .OrderBy(Order)
                .Select(c => new MenuItem(c.Key, Title(c), c.RazorPage, []))
                .ToList();

            // A group with nothing switched on underneath it is hidden.
            if (def.IsGroup && children.Count == 0) continue;

            menu.Add(new MenuItem(def.Key, Title(def), def.RazorPage, children, def.ChildrenAsToggle, def.ChildrenOnPage));
        }
        return menu;
    }

    /// <summary>First enabled child page of a group, for the group's redirect.</summary>
    public async Task<PageDefinition?> GetFirstEnabledChildAsync(string groupKey)
    {
        var pages = await GetPagesAsync();
        return SiteMap.ChildrenOf(groupKey)
            .Where(d => IsOn(d, pages))
            .OrderBy(d => pages.TryGetValue(d.Key, out var p) ? p.SortOrder : d.DefaultOrder)
            .FirstOrDefault();
    }

    public async Task<IReadOnlyList<ShopLinkView>> GetShopLinksAsync(ShopCategory category)
    {
        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;

        var links = await db.ShopLinks.AsNoTracking()
            .Where(l => l.Category == category && l.IsEnabled)
            .OrderBy(l => l.SortOrder).ThenBy(l => l.Id)
            .Select(l => new
            {
                l.Id,
                l.Url,
                Translations = l.Translations.Where(t => t.Culture == culture || t.Culture == fallback).ToList(),
            })
            .ToListAsync();

        return links.Select(l =>
        {
            var t = l.Translations.FirstOrDefault(x => x.Culture == culture && x.Label.Length > 0)
                    ?? l.Translations.FirstOrDefault(x => x.Culture == fallback);
            return new ShopLinkView(l.Id, t?.Label is { Length: > 0 } label ? label : l.Url, t?.Description ?? "", l.Url);
        }).ToList();
    }

    // Re-checked against the allow-lists here too, in case stored JSON predates validation.
    private static string? HeadingStyleOf(EntryItem item)
    {
        var parts = new List<string>(3);
        if (item.HeadingColor is { } c && ContentSanitizer.MatchColor(c) is { } color) parts.Add("color: " + color);
        if (item.HeadingFont is { } f && TextStyles.MatchFont(f) is { } font) parts.Add("font-family: " + font);
        if (item.HeadingSize is { } s && TextStyles.MatchSize(s) is { } size) parts.Add("font-size: " + size);
        return parts.Count == 0 ? null : string.Join("; ", parts);
    }

    /// <summary>
    /// Whether a page is switched on. Pages that can't be switched off (Home; the Live Shows toggle's Upcoming and Past) always are.
    /// Another band's own page (Game) never is.
    /// </summary>
    private bool IsOn(PageDefinition def, Dictionary<string, SitePage> pages) =>
        def.IsFor(tenant.Current.Slug) && (!def.CanDisable || (pages.TryGetValue(def.Key, out var p) && p.IsEnabled));

    private async Task<Dictionary<string, SitePage>> GetPagesAsync() =>
        _pages ??= await db.SitePages.AsNoTracking().ToDictionaryAsync(p => p.PageKey);

    private async Task<Dictionary<string, string>> GetTitlesAsync()
    {
        if (_titles is not null) return _titles;

        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;
        var rows = await db.PageContents.AsNoTracking()
            .Where(c => c.Culture == culture || c.Culture == fallback)
            .Select(c => new { c.PageKey, c.Culture, c.Title })
            .ToListAsync();

        _titles = rows
            .Where(r => r.Title.Length > 0)
            .GroupBy(r => r.PageKey)
            .ToDictionary(g => g.Key, g => (g.FirstOrDefault(r => r.Culture == culture) ?? g.First()).Title);
        return _titles;
    }
}
