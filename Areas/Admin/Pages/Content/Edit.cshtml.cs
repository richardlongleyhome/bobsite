using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Infrastructure;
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
    MediaService media,
    TenantStore tenantStore,
    ILogger<EditModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Key { get; set; } = "";

    /// <summary>The entry just saved in the editor, highlighted in the list (without scrolling to it).</summary>
    [BindProperty(SupportsGet = true)]
    public int? Saved { get; set; }

    /// <summary>Which language tab of the title to show.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Lang { get; set; }

    [BindProperty]
    public TitleInput Input { get; set; } = new();

    public PageDefinition Definition { get; private set; } = default!;
    /// <summary>The titles edited here: this page's, then (for a toggle group such as Live Shows) its sub-pages', which are the toggle's labels.</summary>
    public List<TitleSection> TitleSections { get; } = [];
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

    /// <summary>Home page only: the band's logo, shown in place of the title.</summary>
    public bool ShowsLogo => Key == PageKeys.Home;
    public string? Logo { get; private set; }

    /// <summary>This page's background choice and its own files (kept when the choice changes).</summary>
    public PageBackgroundMode BackgroundMode { get; private set; }
    public string? OwnPicture { get; private set; }
    public string? OwnPhonePicture { get; private set; }
    public string? OwnVideo { get; private set; }

    /// <summary>The site's backgrounds (Settings), for the choices that use them.</summary>
    public TenantInfo Site => tenant.Current;
    public bool SiteHasPicture => Infrastructure.BackgroundImage.IsValid(Site.BackgroundLandscape) || Infrastructure.BackgroundImage.IsValid(Site.BackgroundPortrait);
    public bool SiteHasVideo => Infrastructure.BackgroundImage.IsValid(Site.BackgroundVideo);

    [TempData]
    public string? StatusMessage { get; set; }

    public class TitleInput
    {
        [Required, StringLength(20)]
        public string Culture { get; set; } = "";

        [StringLength(ContentAdminService.TitleMaxLength)]
        public string? Title { get; set; }

        /// <summary>Whose title this is: this page, or one of its toggle sub-pages. Empty means this page.</summary>
        [StringLength(50)]
        public string? PageKey { get; set; }
    }

    public record LanguageEditor(string Culture, string Title, bool Exists, bool IsMachineTranslated, bool IsOutdated, DateTime? UpdatedUtc);

    public record TitleSection(PageDefinition Page, List<LanguageEditor> Editors);

    /// <summary>Shop only: a tile, its heading and its links (managed with the handlers of Admin/Shop/Index).</summary>
    public record TileSummary(ShopCategory Category, string Heading, List<TileLink> Links);
    public record TileLink(int Id, ShopCategory Category, string Label, string Url, bool IsEnabled);

    public List<TileSummary> Tiles { get; } = [];

    /// <summary>The page's fixed strings (Subscribe: the form's labels and messages), or none. See <see cref="Wordings"/>.</summary>
    public IReadOnlyList<WordingItem> WordingItems { get; private set; } = [];

    /// <param name="Texts">The saved wording; for the default language, the built-in English fills any string not yet written.</param>
    /// <param name="Fallbacks">What visitors see for a string left empty: the default language's wording, or the built-in English.</param>
    public record WordingEditor(string Culture, IReadOnlyDictionary<string, string> Texts, IReadOnlyDictionary<string, string> Fallbacks,
        bool Exists, bool IsMachineTranslated, bool IsOutdated, DateTime? UpdatedUtc);

    public List<WordingEditor> WordingEditors { get; } = [];

    /// <summary>
    /// Pages whose titles are edited on the page for <paramref name="def"/>. The sub-pages of a toggle group (Live Shows: Upcoming, Past)
    /// have no edit page of their own: their titles are the toggle's labels, edited with the group.
    /// </summary>
    private static List<PageDefinition> TitlePages(PageDefinition def) =>
        def.ChildrenOnPage ? [def, .. SiteMap.ChildrenOf(def.Key)] : [def];

    /// <summary>The toggle group a sub-page belongs to, if it is edited there.</summary>
    private static PageDefinition? ToggleGroupOf(PageDefinition def) =>
        def.ParentKey is not null && SiteMap.Get(def.ParentKey) is { ChildrenOnPage: true } parent ? parent : null;

    /// <param name="Snippet">The start of the entry's text, enough to tell entries apart.</param>
    public record EntrySummary(
        int Id, string? ThumbnailUrl, string Snippet, int RowCount, int PictureCount,
        DateOnly PostedDate, DateOnly? ExpiryDate, bool IsExpired, IReadOnlyDictionary<string, TranslationState> Languages,
        string? Group = null, int VideoCount = 0);

    /// <summary>
    /// Before any handler: another band's own page doesn't exist here, and a page with an admin page of its own (Game)
    /// isn't edited here; opening it goes to its own page.
    /// </summary>
    public override async Task OnPageHandlerExecutionAsync(Microsoft.AspNetCore.Mvc.Filters.PageHandlerExecutingContext context,
        Microsoft.AspNetCore.Mvc.Filters.PageHandlerExecutionDelegate next)
    {
        if (SiteMap.TryGet(Key, out var def))
        {
            if (!def.IsFor(tenant.Current.Slug))
            {
                context.Result = NotFound();
                return;
            }
            if (def.AdminPage is { } adminPage)
            {
                context.Result = HttpMethods.IsGet(Request.Method) ? RedirectToPage(adminPage) : NotFound();
                return;
            }
        }
        await next();
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (SiteMap.TryGet(Key, out var asked) && ToggleGroupOf(asked) is { } group)
            return RedirectToPage(new { Key = group.Key, Lang });
        if (!await LoadAsync()) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!SiteMap.TryGet(Key, out var def) || !Cultures.Contains(Input.Culture)) return NotFound();
        var page = TitlePages(def).FirstOrDefault(p => p.Key == (string.IsNullOrEmpty(Input.PageKey) ? Key : Input.PageKey));
        if (page is null) return NotFound();

        if (!ModelState.IsValid)
        {
            await LoadAsync();
            Lang = Input.Culture;
            return Page();
        }

        await contentAdmin.SavePageTitleAsync(page.Key, Input.Culture, Input.Title);
        StatusMessage = page == def
            ? $"Saved {Input.Culture.ToUpperInvariant()} title."
            : $"Saved {Input.Culture.ToUpperInvariant()} label for {page.DefaultTitle}.";
        return RedirectToPage(new { Key, Lang = Input.Culture });
    }

    /// <param name="target">A single language to translate, or empty for all.</param>
    /// <param name="page">Whose title to translate (this page or one of its toggle sub-pages), or empty for all of them.</param>
    public async Task<IActionResult> OnPostTranslateAsync(string? target, string? page)
    {
        if (!SiteMap.TryGet(Key, out var def)) return NotFound();
        var pages = TitlePages(def).Where(p => string.IsNullOrEmpty(page) || p.Key == page).ToList();
        if (pages.Count == 0) return NotFound();

        try
        {
            var count = 0;
            foreach (var p in pages)
                count += await contentAdmin.TranslatePageTitleAsync(p.Key, string.IsNullOrEmpty(target) ? null : [target], HttpContext.RequestAborted);
            StatusMessage = count == 0 ? "Nothing to translate."
                : pages.Count == 1 ? $"Title translated into {count} language(s). Review and edit as needed."
                : $"Titles and labels translated ({count} in all). Review and edit as needed.";
        }
        catch (TranslationFailedException ex)
        {
            logger.LogWarning(ex, "Translation failed for page {PageKey}", Key);
            StatusMessage = $"Error: {ex.Message}";
        }

        return RedirectToPage(new { Key, Lang = string.IsNullOrEmpty(target) ? null : target });
    }

    /// <summary>Saves the page's fixed wording (Subscribe: the form's labels and messages) in one language.</summary>
    /// <param name="wording">Wording key → text, from boxes named wording[key].</param>
    public async Task<IActionResult> OnPostWordingAsync(string culture, Dictionary<string, string?> wording)
    {
        if (!SiteMap.TryGet(Key, out var def) || Wordings.For(def.Key).Count == 0 || !Cultures.Contains(culture)) return NotFound();
        await contentAdmin.SaveWordingAsync(def.Key, culture, wording);
        StatusMessage = $"Saved {culture.ToUpperInvariant()} wording.";
        return RedirectToPage(null, null, new { Key, Lang = culture }, "wording");
    }

    public async Task<IActionResult> OnPostTranslateWordingAsync(string? target)
    {
        if (!SiteMap.TryGet(Key, out var def) || Wordings.For(def.Key).Count == 0) return NotFound();
        try
        {
            var count = await contentAdmin.TranslateWordingAsync(def.Key, string.IsNullOrEmpty(target) ? null : [target], HttpContext.RequestAborted);
            StatusMessage = count == 0 ? "Nothing to translate." : $"Wording translated into {count} language(s). Review and edit as needed.";
        }
        catch (TranslationFailedException ex)
        {
            logger.LogWarning(ex, "Wording translation failed for page {PageKey}", Key);
            StatusMessage = $"Error: {ex.Message}";
        }
        return RedirectToPage(null, null, new { Key, Lang = string.IsNullOrEmpty(target) ? null : target }, "wording");
    }

    public async Task<IActionResult> OnPostSortAsync(EntrySortMode mode)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries || def.FixedSort || def.SingleEntry || !Enum.IsDefined(mode)) return NotFound();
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

    /// <summary>
    /// Home page: upload a logo to show in place of the title, or remove it. The file is stored as uploaded (not resized in the browser)
    /// so a PNG keeps its transparent background.
    /// </summary>
    public async Task<IActionResult> OnPostLogoAsync(IFormFile? logoPicture, bool removeLogo)
    {
        if (Key != PageKeys.Home) return NotFound();
        var band = await db.Bands.FirstAsync(b => b.Id == tenant.Current.BandId);
        try
        {
            if (removeLogo)
                band.Logo = null;
            else if (logoPicture is { Length: > 0 })
                band.Logo = MediaService.UrlFor((await media.SaveAsync(logoPicture, 0, 0, HttpContext.RequestAborted)).FileName);
            else
            {
                StatusMessage = "Error: choose a picture to upload.";
                return RedirectToPage(new { Key });
            }
        }
        catch (InvalidDataException ex)
        {
            logger.LogInformation("Logo upload refused: {Reason}", ex.Message);
            StatusMessage = "Error: " + ex.Message;
            return RedirectToPage(new { Key });
        }

        await db.SaveChangesAsync();
        tenantStore.Invalidate();
        StatusMessage = band.Logo is null ? "Logo removed: the home page shows its title again." : "Logo saved: it now shows on the home page in place of the title.";
        return RedirectToPage(new { Key });
    }

    /// <summary>
    /// This page's background: the site's default, always the site's picture or video, or a picture (with an optional phone version)
    /// or a video of its own. New files replace the page's current ones; pictures are resized in the browser first.
    /// </summary>
    public async Task<IActionResult> OnPostBackgroundAsync(PageBackgroundMode mode, IFormFile? picture, IFormFile? phonePicture,
        IFormFile? video, bool removePhone)
    {
        if (!SiteMap.TryGet(Key, out var def) || PageBackgrounds.OwnerKey(def.Key) != def.Key || !Enum.IsDefined(mode)) return NotFound();
        var page = await db.SitePages.FirstOrDefaultAsync(p => p.PageKey == def.Key);
        if (page is null) return NotFound();

        try
        {
            if (picture is { Length: > 0 })
                page.BackgroundPicture = MediaService.UrlFor((await media.SaveAsync(picture, 0, 0, HttpContext.RequestAborted)).FileName);
            if (removePhone)
                page.BackgroundPhonePicture = null;
            else if (phonePicture is { Length: > 0 })
                page.BackgroundPhonePicture = MediaService.UrlFor((await media.SaveAsync(phonePicture, 0, 0, HttpContext.RequestAborted)).FileName);
            if (video is { Length: > 0 })
                page.BackgroundVideo = MediaService.UrlFor((await media.SaveVideoAsync(video, HttpContext.RequestAborted)).FileName);
        }
        catch (InvalidDataException ex)
        {
            logger.LogInformation("Page background upload refused: {Reason}", ex.Message);
            StatusMessage = "Error: " + ex.Message;
            return RedirectToPage(null, null, new { Key }, "background");
        }

        // A choice needs its file: say what's missing, but keep any file just uploaded.
        string? missing = mode switch
        {
            PageBackgroundMode.SiteVideo when Site.BackgroundVideo is null => "The site has no video yet: upload one in Settings first.",
            PageBackgroundMode.OwnPicture when page.BackgroundPicture is null => "Choose a picture for this page.",
            PageBackgroundMode.OwnVideo when page.BackgroundVideo is null => "Choose a video for this page.",
            _ => null,
        };
        if (missing is null) page.BackgroundMode = mode;
        await db.SaveChangesAsync();
        tenantStore.Invalidate();

        StatusMessage = missing is not null ? "Error: " + missing : mode switch
        {
            PageBackgroundMode.Site => "This page now shows the site's background.",
            PageBackgroundMode.SitePicture => "This page now always shows the site's picture.",
            PageBackgroundMode.SiteVideo => "This page now always shows the site's video.",
            PageBackgroundMode.OwnPicture => "This page now shows its own picture.",
            _ => "This page now shows its own video.",
        };
        return RedirectToPage(null, null, new { Key }, "background");
    }

    public async Task<IActionResult> OnPostMoveAsync(int id, int direction)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries || def.SingleEntry) return NotFound();
        await entryAdmin.MoveAsync(Key, id, direction);
        return RedirectToPage(new { Key });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        // A page's one permanent entry (Music) can't be deleted; its contents are edited instead.
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries || def.SingleEntry) return NotFound();
        StatusMessage = await entryAdmin.DeleteAsync(Key, id) ? "Entry deleted." : "Error: that entry no longer exists.";
        return RedirectToPage(new { Key });
    }

    private async Task<bool> LoadAsync()
    {
        if (!SiteMap.TryGet(Key, out var def)) return false;
        Definition = def;
        ViewData["AdminSection"] = "pages";
        if (ShowsLogo) Logo = tenant.Current.Logo;

        var settings = await db.SitePages.AsNoTracking().FirstOrDefaultAsync(p => p.PageKey == def.Key);
        BackgroundMode = settings?.BackgroundMode ?? PageBackgroundMode.Site;
        OwnPicture = settings?.BackgroundPicture;
        OwnPhonePicture = settings?.BackgroundPhonePicture;
        OwnVideo = settings?.BackgroundVideo;

        var titlePages = TitlePages(def);
        var titleKeys = titlePages.Select(p => p.Key).ToList();
        var allRows = await db.PageContents.AsNoTracking().Where(c => titleKeys.Contains(c.PageKey)).ToListAsync();
        foreach (var page in titlePages)
        {
            var rows = allRows.Where(c => c.PageKey == page.Key).ToDictionary(c => c.Culture);
            rows.TryGetValue(SourceCulture, out var source);
            var editors = new List<LanguageEditor>();
            foreach (var culture in Cultures)
            {
                rows.TryGetValue(culture, out var row);
                editors.Add(new LanguageEditor(
                    culture,
                    row?.Title ?? "",
                    row is not null,
                    row?.IsMachineTranslated ?? false,
                    culture != SourceCulture && row is not null && source is not null && row.UpdatedUtc < source.UpdatedUtc,
                    row?.UpdatedUtc));
            }
            TitleSections.Add(new TitleSection(page, editors));
        }

        if (def.ChildrenAsTiles)
        {
            // The Shop's tiles: each one's heading (in the default language) and links, in order.
            var links = await db.ShopLinks.AsNoTracking()
                .OrderBy(l => l.SortOrder).ThenBy(l => l.Id)
                .Select(l => new TileLink(
                    l.Id, l.Category,
                    l.Translations.Where(t => t.Culture == SourceCulture).Select(t => t.Label).FirstOrDefault() ?? "",
                    l.Url, l.IsEnabled))
                .ToListAsync();
            foreach (var (pageKey, category) in SiteMap.ShopTiles)
            {
                var heading = allRows.FirstOrDefault(c => c.PageKey == pageKey && c.Culture == SourceCulture)?.Title;
                Tiles.Add(new TileSummary(category, heading is { Length: > 0 } ? heading : SiteMap.Get(pageKey).DefaultTitle,
                    links.Where(l => l.Category == category).ToList()));
            }
        }

        WordingItems = Wordings.For(def.Key);
        if (WordingItems.Count > 0)
        {
            var wordingRows = await db.PageWordings.AsNoTracking().Where(w => w.PageKey == def.Key).ToDictionaryAsync(w => w.Culture);
            wordingRows.TryGetValue(SourceCulture, out var sourceRow);
            var sourceTexts = Wordings.Read(sourceRow?.TextsJson);
            var fallbacks = WordingItems.ToDictionary(i => i.Key, i => sourceTexts.GetValueOrDefault(i.Key) is { Length: > 0 } s ? s : i.Default);
            foreach (var culture in Cultures)
            {
                wordingRows.TryGetValue(culture, out var row);
                var texts = Wordings.Read(row?.TextsJson);
                var isSource = culture == SourceCulture;
                WordingEditors.Add(new WordingEditor(
                    culture,
                    isSource ? fallbacks : WordingItems.ToDictionary(i => i.Key, i => texts.GetValueOrDefault(i.Key, "")),
                    isSource ? WordingItems.ToDictionary(i => i.Key, i => i.Default) : fallbacks,
                    row is not null,
                    row?.IsMachineTranslated ?? false,
                    !isSource && row is not null && sourceRow is not null && row.UpdatedUtc < sourceRow.UpdatedUtc,
                    row?.UpdatedUtc));
            }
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
                var thumbnail = layout.Items.Select(i => i.Type switch
                {
                    ItemType.Image when i.Image is not null => MediaService.UrlFor(i.Image),
                    ItemType.Gallery when i.Photos?.FirstOrDefault()?.Thumb is { } thumb => MediaService.UrlFor(thumb),
                    ItemType.Videos when i.Videos?.FirstOrDefault()?.YouTubeId is { } video && EntryJson.IsYouTubeId(video)
                        => $"https://i.ytimg.com/vi/{video}/mqdefault.jpg",
                    _ => null,
                }).FirstOrDefault(f => f is not null);

                Entries.Add(new EntrySummary(
                    e.Id,
                    thumbnail,
                    snippet.Length > 160 ? snippet[..160] + "…" : snippet,
                    layout.Rows.Count,
                    layout.Items.Sum(i => i.Type == ItemType.Image ? 1 : i.Type == ItemType.Gallery ? i.Photos?.Count ?? 0 : 0),
                    e.PostedDate,
                    e.ExpiryDate,
                    e.IsExpired(today),
                    EntryStatus.Languages(e, Cultures, SourceCulture),
                    group,
                    layout.Items.Sum(i => i.Type == ItemType.Videos ? i.Videos?.Count ?? 0 : 0)));
            }
        }

        return true;
    }
}
