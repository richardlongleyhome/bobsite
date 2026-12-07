using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Services.Translation;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Shop;

public class EditModel(
    AppDbContext db,
    ITenantContext tenant,
    ContentAdminService contentAdmin,
    ITranslationService translator,
    ILogger<EditModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int Id { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Lang { get; set; }

    [BindProperty]
    public LinkInput Link { get; set; } = new();

    [BindProperty]
    public TextInput Text { get; set; } = new();

    public ShopLink Entity { get; private set; } = default!;
    public string SourceCulture => tenant.Current.DefaultCulture;
    public IReadOnlyList<string> Cultures => tenant.Current.Cultures;
    public bool CanTranslate => translator.IsConfigured;

    [TempData]
    public string? StatusMessage { get; set; }

    public class LinkInput
    {
        public ShopCategory Category { get; set; }

        [Required, Url, StringLength(1000), Display(Name = "URL")]
        public string Url { get; set; } = "";

        [Display(Name = "Show on site")]
        public bool IsEnabled { get; set; }
    }

    public class TextInput
    {
        [Required, StringLength(20)]
        public string Culture { get; set; } = "";

        [StringLength(ContentAdminService.LabelMaxLength)]
        public string? Label { get; set; }

        [StringLength(ContentAdminService.DescriptionMaxLength)]
        public string? Description { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync()) return NotFound();
        Link = new LinkInput { Category = Entity.Category, Url = Entity.Url, IsEnabled = Entity.IsEnabled };
        return Page();
    }

    public async Task<IActionResult> OnPostLinkAsync()
    {
        if (!await LoadAsync()) return NotFound();

        // Only validate the link form. (The label form's fields weren't posted, and their errors may not be under "Text."
        // because binding falls back to no prefix when nothing with the prefix was sent, so clear everything first.)
        ValidateOnly(Link, nameof(Link));
        if (!ContentSanitizer.IsSafeExternalUrl(Link.Url))
            ModelState.AddModelError("Link.Url", "Enter a full https:// address.");
        if (!Enum.IsDefined(Link.Category))
            ModelState.AddModelError("Link.Category", "Choose a category.");
        if (!ModelState.IsValid) return Page();

        Entity.Category = Link.Category;
        Entity.Url = Link.Url.Trim();
        Entity.IsEnabled = Link.IsEnabled;
        await db.SaveChangesAsync();

        StatusMessage = "Link saved.";
        return RedirectToPage(new { Id });
    }

    public async Task<IActionResult> OnPostTextAsync()
    {
        if (!await LoadAsync() || !Cultures.Contains(Text.Culture)) return NotFound();

        // Only validate the label form (see OnPostLinkAsync).
        ValidateOnly(Text, nameof(Text));
        if (!ModelState.IsValid)
        {
            Link = new LinkInput { Category = Entity.Category, Url = Entity.Url, IsEnabled = Entity.IsEnabled };
            Lang = Text.Culture;
            return Page();
        }

        await contentAdmin.SaveShopLinkTextAsync(Entity, Text.Culture, Text.Label, Text.Description);
        StatusMessage = $"Saved {Text.Culture.ToUpperInvariant()}.";
        return RedirectToPage(new { Id, Lang = Text.Culture });
    }

    public async Task<IActionResult> OnPostTranslateAsync(string? target)
    {
        if (!await LoadAsync()) return NotFound();

        try
        {
            var count = await contentAdmin.TranslateShopLinkAsync(Entity, string.IsNullOrEmpty(target) ? null : [target], HttpContext.RequestAborted);
            StatusMessage = count == 0 ? "Nothing to translate." : $"Translated into {count} language(s).";
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
        {
            logger.LogWarning(ex, "Translation failed for shop link {Id}", Id);
            StatusMessage = $"Error: {ex.Message}";
        }
        return RedirectToPage(new { Id, Lang = target });
    }

    /// <summary>The page has two forms, each posting only its own fields: check just the one that was sent.</summary>
    private void ValidateOnly(object form, string prefix)
    {
        ModelState.Clear();
        TryValidateModel(form, prefix);
    }

    private async Task<bool> LoadAsync()
    {
        ViewData["AdminSection"] = "pages";
        var entity = await db.ShopLinks.Include(l => l.Translations).FirstOrDefaultAsync(l => l.Id == Id);
        if (entity is null) return false;
        Entity = entity;
        if (Lang is null || !Cultures.Contains(Lang)) Lang = SourceCulture;
        return true;
    }
}
