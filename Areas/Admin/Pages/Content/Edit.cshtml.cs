using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Services;
using BobSite.Services.Translation;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Content;

/// <summary>
/// Edits the title and body of one page in every language. The default language is the
/// source; other languages can be auto-translated from it and then corrected by hand.
/// </summary>
public class EditModel(
    AppDbContext db,
    ITenantContext tenant,
    ContentAdminService contentAdmin,
    ITranslationService translator,
    ILogger<EditModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string Key { get; set; } = "";

    /// <summary>Which language tab to show.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Lang { get; set; }

    [BindProperty]
    public EditorInput Input { get; set; } = new();

    public PageDefinition Definition { get; private set; } = default!;
    public List<LanguageEditor> Editors { get; } = [];
    public string SourceCulture => tenant.Current.DefaultCulture;
    public bool CanTranslate => translator.IsConfigured;
    public string TranslatorName => translator.ProviderName;

    [TempData]
    public string? StatusMessage { get; set; }

    public class EditorInput
    {
        [Required, StringLength(20)]
        public string Culture { get; set; } = "";

        [StringLength(ContentAdminService.TitleMaxLength)]
        public string? Title { get; set; }

        [StringLength(200_000)]
        public string? BodyHtml { get; set; }
    }

    public record LanguageEditor(string Culture, string Title, string BodyHtml, bool Exists, bool IsMachineTranslated, bool IsOutdated, DateTime? UpdatedUtc);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync()) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync()
    {
        if (!SiteMap.TryGet(Key, out _) || !tenant.Current.Cultures.Contains(Input.Culture)) return NotFound();

        if (!ModelState.IsValid)
        {
            await LoadAsync();
            Lang = Input.Culture;
            return Page();
        }

        await contentAdmin.SavePageContentAsync(Key, Input.Culture, Input.Title, Input.BodyHtml);
        StatusMessage = $"Saved {Input.Culture.ToUpperInvariant()}.";
        return RedirectToPage(new { Key, Lang = Input.Culture });
    }

    /// <param name="target">A single language to translate, or empty for all.</param>
    public async Task<IActionResult> OnPostTranslateAsync(string? target)
    {
        if (!SiteMap.TryGet(Key, out _)) return NotFound();

        try
        {
            var count = await contentAdmin.TranslatePageAsync(Key, string.IsNullOrEmpty(target) ? null : [target], HttpContext.RequestAborted);
            StatusMessage = count == 0 ? "Nothing to translate." : $"Translated into {count} language(s). Review and edit as needed.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            logger.LogWarning(ex, "Translation failed for page {PageKey}", Key);
            StatusMessage = $"Error: {ex.Message}";
        }

        return RedirectToPage(new { Key, Lang = string.IsNullOrEmpty(target) ? null : target });
    }

    private async Task<bool> LoadAsync()
    {
        if (!SiteMap.TryGet(Key, out var def)) return false;
        Definition = def;
        ViewData["AdminSection"] = "pages";

        var rows = await db.PageContents.AsNoTracking().Where(c => c.PageKey == Key).ToDictionaryAsync(c => c.Culture);
        rows.TryGetValue(SourceCulture, out var source);

        foreach (var culture in tenant.Current.Cultures)
        {
            rows.TryGetValue(culture, out var row);
            Editors.Add(new LanguageEditor(
                culture,
                row?.Title ?? "",
                row?.BodyHtml ?? "",
                row is not null,
                row?.IsMachineTranslated ?? false,
                culture != SourceCulture && row is not null && source is not null && row.UpdatedUtc < source.UpdatedUtc,
                row?.UpdatedUtc));
        }

        if (Lang is null || !tenant.Current.Cultures.Contains(Lang)) Lang = SourceCulture;
        return true;
    }
}
