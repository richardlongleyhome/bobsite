using System.Text.Json;
using BobSite.Data.Entities;
using BobSite.Localization;
using BobSite.Services.Entries;
using BobSite.Services.Media;
using BobSite.Services.Translation;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BobSite.Areas.Admin.Pages.Content;

/// <summary>
/// The page editor for one entry. The layout (rows of 1–3 items) is edited in the default language;
/// other languages show the same layout with only the text editable. The browser-side editor
/// (wwwroot/js/entry-editor.js) posts the whole entry back as JSON; it is validated and sanitised here.
/// </summary>
public class EntryModel(
    ITenantContext tenant,
    EntryAdminService entryAdmin,
    MediaService media,
    ITranslationService translator,
    YouTubeLookup youTube,
    ILogger<EntryModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Key { get; set; } = "";

    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    /// <summary>Set after a plain save: the editor shows "saved" briefly, then returns to the page's list of entries.</summary>
    [BindProperty(SupportsGet = true)]
    public bool Done { get; set; }

    /// <summary>Which language tab to open.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Lang { get; set; }

    /// <summary>The editor's state: { layout, texts }.</summary>
    [BindProperty]
    public string? EditorJson { get; set; }

    [BindProperty]
    public DateOnly? PostedDate { get; set; }

    [BindProperty]
    public DateOnly? ExpiryDate { get; set; }

    /// <summary>"save", "translate" (all languages) or "translate:{culture}".</summary>
    [BindProperty]
    public string? Command { get; set; }

    public PageDefinition Definition { get; private set; } = default!;
    public bool IsNew => Id is null or 0;

    /// <summary>"New entry" / "Edit entry"; on a page with one permanent entry (Music), "Edit videos".</summary>
    public string Heading => Definition.SingleEntry ? "Edit videos" : IsNew ? "New entry" : "Edit entry";
    public bool ShowDates { get; private set; }

    /// <summary>Live Shows: entries are gigs, shown under Upcoming or Past by their date.</summary>
    public bool IsGigList => EntryAdminService.IsGigList(Definition);
    public EntrySortMode SortMode { get; private set; }
    public string SourceCulture => tenant.Current.DefaultCulture;
    public bool CanTranslate => translator.IsConfigured;
    public bool HasOtherLanguages => tenant.Current.Cultures.Count > 1;

    /// <summary>JSON handed to the browser-side editor.</summary>
    public string EditorData { get; private set; } = "{}";

    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadPageAsync()) return NotFound();

        // A page with one permanent entry (Music) always opens that entry.
        if (IsNew && Definition.SingleEntry && await entryAdmin.FirstIdAsync(Key) is { } only)
            return RedirectToPage(new { Key, Id = only, Lang });

        PageEntry? entry = null;
        if (!IsNew && (entry = await entryAdmin.FindAsync(Key, Id!.Value)) is null) return NotFound();
        if (entry is not null && !EntryJson.IsReadable(entry)) return Damaged(entry);

        PostedDate = entry?.PostedDate ?? EntrySorting.Today;
        ExpiryDate = entry?.ExpiryDate;
        LoadStored(entry);
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!await LoadPageAsync()) return NotFound();

        PageEntry? entry = null;
        if (!IsNew && (entry = await entryAdmin.FindAsync(Key, Id!.Value)) is null) return NotFound();
        if (entry is not null && !EntryJson.IsReadable(entry)) return Damaged(entry); // e.g. an editor tab opened before the damage

        EntrySubmission? submission = null;
        try
        {
            submission = string.IsNullOrEmpty(EditorJson) ? null : JsonSerializer.Deserialize<EntrySubmission>(EditorJson, EntryJson.Options);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Unreadable entry editor data for page {PageKey}", Key);
        }

        if (submission is null)
        {
            ErrorMessage = "The editor's data couldn't be read, so nothing was saved. Please reload the page and try again.";
            LoadStored(entry);
            return Page();
        }

        submission.PostedDate = PostedDate;
        submission.ExpiryDate = ExpiryDate;

        var (saved, error) = await entryAdmin.SaveAsync(Definition, entry, submission);
        if (error is not null || saved is null)
        {
            // Show the editor again with what was posted, so no work is lost.
            ErrorMessage = error ?? "Nothing was saved.";
            BuildEditorData(submission.Layout, submission.Texts, entry);
            return Page();
        }

        StatusMessage = IsNew ? "Entry added." : "Entry saved.";

        if (Command is not null && Command.StartsWith("translate", StringComparison.Ordinal))
        {
            var target = Command.Length > "translate:".Length ? Command["translate:".Length..] : null;
            try
            {
                var count = await entryAdmin.TranslateAsync(saved, target is null ? null : [target], HttpContext.RequestAborted);
                StatusMessage = $"Saved, and translated into {count} language(s). Review and edit as needed.";
                Lang = target ?? Lang;
            }
            catch (TranslationFailedException ex)
            {
                logger.LogWarning(ex, "Translation failed for entry {EntryId}", saved.Id);
                StatusMessage = $"Error: saved, but the translation failed: {ex.Message}";
            }
        }

        // After a plain save the editor shows "saved" briefly, then goes back to the page's list of entries (Done), to add another
        // or see where this one sits. After translating, stay in the editor to review the translation.
        var translated = Command is not null && Command.StartsWith("translate", StringComparison.Ordinal);
        return RedirectToPage(new { Key, Id = saved.Id, Lang, Done = translated ? (bool?)null : true });
    }

    /// <summary>A YouTube video's title, for the editor when a video is added: { title } or { error }.</summary>
    public async Task<IActionResult> OnGetVideoInfoAsync(string? id)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries) return NotFound();
        var info = await youTube.LookupAsync(id ?? "", HttpContext.RequestAborted);
        return new JsonResult(new { title = info.Title, error = info.Error });
    }

    /// <summary>Receives a picture that the browser has already resized. Returns JSON for the editor.</summary>
    public async Task<IActionResult> OnPostUploadAsync(IFormFile? file, int width, int height)
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries) return NotFound();
        if (file is null) return BadRequest(new { error = "No file was received." });

        try
        {
            var saved = await media.SaveAsync(file, width, height, HttpContext.RequestAborted);
            return new JsonResult(new { file = saved.FileName, url = MediaService.UrlFor(saved.FileName), width = saved.Width, height = saved.Height });
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>True when the entry's saved data couldn't be read: the page shows a message instead of the editor.</summary>
    public bool IsDamaged { get; private set; }

    /// <summary>Refuses to edit an entry whose saved data is damaged, so it isn't overwritten with an empty one, and logs it for repair.</summary>
    private PageResult Damaged(PageEntry entry)
    {
        logger.LogError("Entry {EntryId} on page {PageKey} (band {BandId}) has saved data that can't be read; editing refused so it isn't overwritten.",
            entry.Id, Key, entry.BandId);
        IsDamaged = true;
        ErrorMessage = "This entry's saved content couldn't be read, so it can't be opened in the editor. "
                       + "It has been left exactly as it is, so it can still be repaired. Please report this to whoever looks after the site.";
        return Page();
    }

    private void LoadStored(PageEntry? entry)
    {
        var layout = entry is null ? (Definition.SingleEntry ? EntryLayout.CreateVideos() : EntryLayout.CreateDefault()) : EntryJson.DeserializeLayout(entry.LayoutJson);
        var texts = tenant.Current.Cultures.ToDictionary(
            c => c,
            c => EntryJson.DeserializeTexts(entry?.Texts.FirstOrDefault(t => t.Culture == c)?.ContentJson));
        BuildEditorData(layout, texts, entry);
    }

    private async Task<bool> LoadPageAsync()
    {
        if (!SiteMap.TryGet(Key, out var def) || !def.HasEntries) return false;
        Definition = def;
        ViewData["AdminSection"] = "pages";
        SortMode = await entryAdmin.GetSortModeAsync(def);
        ShowDates = SortMode.UsesDates() || SiteMap.ShowingEntriesOf(def.Key).Any();
        defaultFont = await entryAdmin.GetPageFontAsync(def) ?? tenant.Current.DefaultFont;
        if (Lang is null || !tenant.Current.Cultures.Contains(Lang)) Lang = SourceCulture;
        return true;
    }

    /// <summary>The font for text with no font of its own: the page's, else the band's; null = the site's standard font.</summary>
    private string? defaultFont;

    private void BuildEditorData(EntryLayout layout, Dictionary<string, Dictionary<string, string>> texts, PageEntry? entry)
    {
        var states = entry is null ? null : EntryStatus.Languages(entry, tenant.Current.Cultures, SourceCulture);

        var data = new
        {
            layout,
            texts,
            source = SourceCulture,
            lang = Lang,
            cultures = tenant.Current.Cultures.Select(c => new
            {
                code = c,
                name = BandCultureMiddleware.DisplayName(c),
                state = states is null ? null : TranslationStatus.Badge(states[c]).Label,
            }),
            canTranslate = CanTranslate,
            fonts = TextStyles.Fonts.Select(f => new { name = f.Name, stack = f.Stack }),
            defaultFont = TextStyles.NameOf(defaultFont) is null ? null : defaultFont,
            defaultFontName = TextStyles.NameOf(defaultFont) ?? TextStyles.StandardFontName,
            sizes = TextStyles.Sizes.Select(s => new { name = s.Name, value = s.Value }),
            uploadUrl = Url.Page("/Content/Entry", "Upload", new { key = Key }),
            videoInfoUrl = Url.Page("/Content/Entry", "VideoInfo", new { key = Key }),
            singleEntry = Definition.SingleEntry,
            maxUploadBytes = MediaService.MaxBytes,
        };
        // The default encoder escapes <, > and &, so this is safe inside <script type="application/json">.
        EditorData = JsonSerializer.Serialize(data, EntryJson.Options);
    }
}
