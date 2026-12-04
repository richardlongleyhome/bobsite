using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Infrastructure;
using BobSite.Services;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Settings;

public class IndexModel(AppDbContext db, ITenantContext tenant, TenantStore tenantStore) : PageModel
{
    [BindProperty]
    public GeneralInput General { get; set; } = new();

    [BindProperty]
    public string? NewCulture { get; set; }

    public Band Band { get; private set; } = default!;
    public List<BandLanguage> Languages { get; private set; } = [];
    public List<SelectListItem> AvailableCultures { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    public class GeneralInput
    {
        [Required, StringLength(200), Display(Name = "Band name")]
        public string Name { get; set; } = "";

        [StringLength(500), Display(Name = "Landscape background (desktop / tablet)")]
        public string? BackgroundLandscape { get; set; }

        [StringLength(500), Display(Name = "Portrait background (phone)")]
        public string? BackgroundPortrait { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        await LoadAsync();
        General = new GeneralInput
        {
            Name = Band.Name,
            BackgroundLandscape = Band.BackgroundLandscape,
            BackgroundPortrait = Band.BackgroundPortrait,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostGeneralAsync()
    {
        await LoadAsync();

        if (!string.IsNullOrWhiteSpace(General.BackgroundLandscape) && !BackgroundImage.IsValid(General.BackgroundLandscape.Trim()))
            ModelState.AddModelError("General.BackgroundLandscape", "Use a site path like /bands/" + Band.Slug + "/bg-landscape.jpg or an https:// URL.");
        if (!string.IsNullOrWhiteSpace(General.BackgroundPortrait) && !BackgroundImage.IsValid(General.BackgroundPortrait.Trim()))
            ModelState.AddModelError("General.BackgroundPortrait", "Use a site path like /bands/" + Band.Slug + "/bg-portrait.jpg or an https:// URL.");
        if (!ModelState.IsValid) return Page();

        Band.Name = ContentSanitizer.CleanText(General.Name, 200);
        Band.BackgroundLandscape = NullIfEmpty(General.BackgroundLandscape);
        Band.BackgroundPortrait = NullIfEmpty(General.BackgroundPortrait);
        await db.SaveChangesAsync();
        tenantStore.Invalidate();

        StatusMessage = "Settings saved.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostAddLanguageAsync()
    {
        await LoadAsync();
        string culture;
        try
        {
            culture = BandProvisioning.NormaliseCulture(NewCulture ?? "");
        }
        catch (CultureNotFoundException)
        {
            StatusMessage = "Error: choose a language.";
            return RedirectToPage();
        }

        if (Languages.All(l => l.Culture != culture))
        {
            db.BandLanguages.Add(new BandLanguage { Culture = culture, SortOrder = Languages.Count == 0 ? 0 : Languages.Max(l => l.SortOrder) + 1 });
            await db.SaveChangesAsync();
            tenantStore.Invalidate();
        }

        StatusMessage = $"Added {CultureInfo.GetCultureInfo(culture).EnglishName}. Translate your pages from the Pages screen.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleLanguageAsync(int id)
    {
        await LoadAsync();
        var lang = Languages.FirstOrDefault(l => l.Id == id);
        if (lang is null) return NotFound();
        if (lang.Culture == Band.DefaultCulture)
        {
            StatusMessage = "Error: the default language can't be switched off.";
            return RedirectToPage();
        }

        lang.IsEnabled = !lang.IsEnabled;
        await db.SaveChangesAsync();
        tenantStore.Invalidate();
        StatusMessage = $"{CultureInfo.GetCultureInfo(lang.Culture).EnglishName} is now {(lang.IsEnabled ? "shown" : "hidden")} on the site. Its translations are kept.";
        return RedirectToPage();
    }

    /// <summary>Takes a language off the site completely, deleting its translations (Hide keeps them).</summary>
    public async Task<IActionResult> OnPostRemoveLanguageAsync(int id)
    {
        await LoadAsync();
        var lang = Languages.FirstOrDefault(l => l.Id == id);
        if (lang is null) return NotFound();
        if (lang.Culture == Band.DefaultCulture)
        {
            StatusMessage = "Error: the default language can't be removed. Make another language the default first.";
            return RedirectToPage();
        }

        // All band-scoped, so the global query filter limits these deletes to this band.
        var culture = lang.Culture;
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            await db.PageContents.Where(c => c.Culture == culture).ExecuteDeleteAsync();
            await db.PageEntryTexts.Where(t => t.Culture == culture).ExecuteDeleteAsync();
            await db.ShopLinkTranslations.Where(t => t.Culture == culture).ExecuteDeleteAsync();
            db.BandLanguages.Remove(lang);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        tenantStore.Invalidate();

        StatusMessage = $"Removed {CultureInfo.GetCultureInfo(culture).EnglishName} and its translations.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostMakeDefaultAsync(int id)
    {
        await LoadAsync();
        var lang = Languages.FirstOrDefault(l => l.Id == id);
        if (lang is null) return NotFound();

        lang.IsEnabled = true;
        Band.DefaultCulture = lang.Culture;
        await db.SaveChangesAsync();
        tenantStore.Invalidate();
        StatusMessage = $"{CultureInfo.GetCultureInfo(lang.Culture).EnglishName} is now the default (source) language.";
        return RedirectToPage();
    }

    private async Task LoadAsync()
    {
        ViewData["AdminSection"] = "settings";
        var bandId = tenant.Current.BandId;
        Band = await db.Bands.Include(b => b.Domains).FirstAsync(b => b.Id == bandId);
        Languages = await db.BandLanguages.OrderBy(l => l.SortOrder).ThenBy(l => l.Culture).ToListAsync();

        var used = Languages.Select(l => l.Culture).ToHashSet();
        AvailableCultures = CultureInfo.GetCultures(CultureTypes.NeutralCultures)
            .Where(c => !string.IsNullOrEmpty(c.Name) && !used.Contains(c.Name))
            .OrderBy(c => c.EnglishName)
            .Select(c => new SelectListItem($"{c.EnglishName} ({c.Name})", c.Name))
            .ToList();
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
