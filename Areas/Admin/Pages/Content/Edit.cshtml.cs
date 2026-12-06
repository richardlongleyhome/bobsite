using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Services.Entries;
using BobSite.Services.Media;
using BobSite.Services.Translation;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Content;

/// <summary>
/// One page in the admin: its title in every language, how its entries are sorted, and
/// a grid of its entries (minimised view) to open, reorder or delete them.
/// </summary>
public class EditModel(
    AppDbContext db,
    ITenantContext tenant,
    ContentAdminService contentAdmin,
    EntryAdminService entryAdmin,
    ITranslationService translator,
    ILogger<EditModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Key { get; set; } = "";

    /// <summary>Which language tab of the title to show.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Lang { get; set; }

    [BindProperty]
    public TitleInput Input { get; set; } = new();

    public PageDefinition Definition { get; private set; } = default!;
    public List<LanguageEditor> Editors { get; } = [];
    public string SourceCulture => tenant.Current.DefaultCulture;
    public IReadOnlyList<string> Cultures => tenant.Current.Cultures;
    public bool CanTranslate => translator.IsConfigured;

    public EntrySortMode SortMode { get; private set; }

    /// <summary>This page's default font, or null to use the band's.</summary>
    public string? PageFont { get; private set; }

    /// <summary>The band's default font name (Settings), for "Same as the site (…)".</summary>
    public string SiteFontName => TextStyles.NameOf(tenant.Current.DefaultFont) ?? TextStyles.StandardFontName;
    public List<EntrySummary> Entries { get; } = [];

    /// <summary>For Upcoming/Past: the page whose entries are shown here.</summary>
    public PageDefinition? EntriesFrom { get; private set; }

    /// <summary>Pages that show this page's entries (Live → Upcoming, Past).</summary>
    public List<PageDefinition> ShownOn { get; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    public class TitleInput
    {
        [Required, StringLength(20)]
        public string Culture { get; set; } = "";

        [StringLength(ContentAdminService.TitleMaxLength)]
        public string? Title { get; set; }
    }

    public record LanguageEditor(string Culture, string Title, bool Exists, bool IsMachineTranslated, bool IsOutdated, DateTime? UpdatedUtc);

    /// <param name="Snippet">The start of the entry's text, enough to tell entries apart.</param>
    public record EntrySummary(
        int Id, string? ThumbnailUrl, string Snippet, int RowCount, int PictureCount,
        DateOnly PostedDate, DateOnly? ExpiryDate, bool IsExpired, IReadOnlyDictionary<string, TranslationState> Languages,
        string? Group = null);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync()) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!SiteMap.TryGet(Key, out _) || !Cultures.Contains(Input.Culture)) return NotFound();

        if (!ModelState.IsValid)
        {
            await LoadAsync();
            Lang = Input.Culture;
            return Page();
        }

        await contentAdmin.SavePageTitleAsync(Key, Input.Culture, Input.Title);
        StatusMessage = $"Saved {Input.Culture.ToUpperInvariant()} title.";
        return RedirectToPage(new { Key, Lang = Input.Culture });
    }

    /// <param name="target">A single language to translate, or empty for all.</param>
    public async Task<IActionResult> OnPostTranslateAsync(string? target)
    {
        if (!SiteMap.TryGet(Key, out _)) return NotFound();

        try
        {
            var count = await contentAdmin.TranslatePageTitleAsync(Key, string.IsNullOrEmpty(target) ? null : [target], HttpContext.RequestAborted);
            StatusMessage = count == 0 ? "Nothing to translate." : $"Title translated into {count} language(s). Review and edit as needed.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            logger.LogWarning(ex, "Translation failed for page {PageKey}", Key);
            StatusMessage = $"Error: {ex.Message}";
        }

        return RedirectToPage(new { Key, Lang = string.IsNullOrEmpty(target) ? null : target });
    }

    public async Task<IActionResult> OnPostSortAsync(EntrySortMode mode)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries || def.FixedSort || !Enum.IsDefined(mode)) return NotFound();
        await entryAdmin.SetSortModeAsync(def, mode);
        StatusMessage = $"Entries are now sorted by {mode.Describe().ToLowerInvariant()}.";
        return RedirectToPage(new { Key });
    }

    /// <param name="font">One of TextStyles.Fonts, or empty to use the site's default font.</param>
    public async Task<IActionResult> OnPostFontAsync(string? font)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries) return NotFound();
        if (!string.IsNullOrEmpty(font) && TextStyles.MatchFont(font) is null) return BadRequest();
        await entryAdmin.SetPageFontAsync(def, font);
        var name = TextStyles.NameOf(TextStyles.MatchFont(font ?? ""));
        StatusMessage = name is null ? $"This page now uses the site's default font ({SiteFontName})." : $"This page's default font is now {name}.";
        return RedirectToPage(new { Key });
    }

    public async Task<IActionResult> OnPostMoveAsync(int id, int direction)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries) return NotFound();
        await entryAdmin.MoveAsync(Key, id, direction);
        return RedirectToPage(new { Key });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries) return NotFound();
        StatusMessage = await entryAdmin.DeleteAsync(Key, id) ? "Entry deleted." : "Error: that entry no longer exists.";
        return RedirectToPage(new { Key });
    }

    private async Task<bool> LoadAsync()
    {
        if (!SiteMap.TryGet(Key, out var def)) return false;
        Definition = def;
        ViewData["AdminSection"] = "pages";

        var rows = await db.PageContents.AsNoTracking().Where(c => c.PageKey == Key).ToDictionaryAsync(c => c.Culture);
        rows.TryGetValue(SourceCulture, out var source);

        foreach (var culture in Cultures)
        {
            rows.TryGetValue(culture, out var row);
            Editors.Add(new LanguageEditor(
                culture,
                row?.Title ?? "",
                row is not null,
                row?.IsMachineTranslated ?? false,
                culture != SourceCulture && row is not null && source is not null && row.UpdatedUtc < source.UpdatedUtc,
                row?.UpdatedUtc));
        }

        if (Lang is null || !Cultures.Contains(Lang)) Lang = SourceCulture;

        if (def.EntriesFrom is not null) EntriesFrom = SiteMap.Get(def.EntriesFrom);
        ShownOn.AddRange(SiteMap.ShowingEntriesOf(Key));

        if (def.HasEntries)
        {
            SortMode = await entryAdmin.GetSortModeAsync(def);
            PageFont = await entryAdmin.GetPageFontAsync(def);
            var entries = await db.PageEntries.AsNoTracking().Include(e => e.Texts).Where(e => e.PageKey == Key).ToListAsync();
            var today = EntrySorting.Today;

            // Gigs: listed as visitors see them, Upcoming (soonest first) then Past (most recent first).
            var ordered = ShownOn.Count > 0
                ? ShownOn.SelectMany(view => EntrySorting.Sort(entries.Where(e => e.IsExpired(today) == view.ShowsExpired), view.DefaultSort)
                    .Select(e => (Entry: e, Group: (string?)view.DefaultTitle)))
                : EntrySorting.Sort(entries, SortMode).Select(e => (Entry: e, Group: (string?)null));

            foreach (var (e, group) in ordered)
            {
                var layout = EntryJson.DeserializeLayout(e.LayoutJson);
                var texts = EntryJson.DeserializeTexts(e.Texts.FirstOrDefault(t => t.Culture == SourceCulture)?.ContentJson);
                var snippet = string.Join(" ", layout.HeadingItemIds.Concat(layout.TextItemIds)
                        .Select(id => ContentSanitizer.ToPlainText(texts.GetValueOrDefault(id, ""), 200)))
                    .Trim();
                var firstImage = layout.Items.Select(i => i.Type switch
                {
                    ItemType.Image => i.Image,
                    ItemType.Gallery => i.Photos?.FirstOrDefault()?.Thumb,
                    _ => null,
                }).FirstOrDefault(f => f is not null);

                Entries.Add(new EntrySummary(
                    e.Id,
                    firstImage is null ? null : MediaService.UrlFor(firstImage),
                    snippet.Length > 160 ? snippet[..160] + "…" : snippet,
                    layout.Rows.Count,
                    layout.Items.Sum(i => i.Type == ItemType.Image ? 1 : i.Type == ItemType.Gallery ? i.Photos?.Count ?? 0 : 0),
                    e.PostedDate,
                    e.ExpiryDate,
                    e.IsExpired(today),
                    EntryStatus.Languages(e, Cultures, SourceCulture),
                    group));
            }
        }

        return true;
    }
}
