using System.ComponentModel.DataAnnotations;
using System.Globalization;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Infrastructure;
using BobSite.Services;
using BobSite.Services.Entries;
using BobSite.Services.Media;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Settings;

public class IndexModel(AppDbContext db, ITenantContext tenant, TenantStore tenantStore, MediaService media, ILogger<IndexModel> logger) : PageModel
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

        /// <summary>One of TextStyles.Fonts, or empty for the site's standard font.</summary>
        [StringLength(200), Display(Name = "Default font")]
        public string? DefaultFont { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        await LoadAsync();
        General = new GeneralInput
        {
            Name = Band.Name,
            DefaultFont = Band.DefaultFont,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostGeneralAsync()
    {
        await LoadAsync();

        var font = string.IsNullOrEmpty(General.DefaultFont) ? null : TextStyles.MatchFont(General.DefaultFont);
        if (!string.IsNullOrEmpty(General.DefaultFont) && font is null)
            ModelState.AddModelError("General.DefaultFont", "Choose a font from the list.");
        if (!ModelState.IsValid) return Page();

        Band.Name = ContentSanitizer.CleanText(General.Name, 200);
        Band.DefaultFont = font;
        await db.SaveChangesAsync();
        tenantStore.Invalidate();

        StatusMessage = "Settings saved.";
        return RedirectToPage();
    }

    /// <summary>
    /// Background pictures, the darkness of the black layer over them, and which part stays in view when cropped. The main picture is used on every
    /// screen; the phone picture, if there is one, replaces it on screens taller than they are wide.
    /// A new file replaces the current picture; "remove" clears it. Pictures are resized in the browser first.
    /// The video (MP4, stored as uploaded) plays over the picture on every screen when it is the default, or on pages that choose it.
    /// </summary>
    public async Task<IActionResult> OnPostBackgroundAsync(IFormFile? mainPicture, IFormFile? phonePicture, IFormFile? video,
        bool removeMain, bool removePhone, bool removeVideo, BackgroundKind defaultBackground, int darkness, int focus)
    {
        await LoadAsync();
        try
        {
            if (removeMain) Band.BackgroundLandscape = null;
            if (removePhone) Band.BackgroundPortrait = null;
            if (removeVideo) Band.BackgroundVideo = null;
            if (mainPicture is { Length: > 0 })
                Band.BackgroundLandscape = MediaService.UrlFor((await media.SaveAsync(mainPicture, 0, 0, HttpContext.RequestAborted)).FileName);
            if (phonePicture is { Length: > 0 })
                Band.BackgroundPortrait = MediaService.UrlFor((await media.SaveAsync(phonePicture, 0, 0, HttpContext.RequestAborted)).FileName);
            if (video is { Length: > 0 })
                Band.BackgroundVideo = MediaService.UrlFor((await media.SaveVideoAsync(video, HttpContext.RequestAborted)).FileName);
        }
        catch (InvalidDataException ex)
        {
            // The file wasn't a picture we accept, or was too big: say so, and change nothing.
            logger.LogInformation("Background upload refused: {Reason}", ex.Message);
            StatusMessage = "Error: " + ex.Message;
            return RedirectToPage();
        }

        Band.BackgroundDarkness = Math.Clamp(darkness, BackgroundImage.MinDarkness, BackgroundImage.MaxDarkness);
        Band.BackgroundFocus = BackgroundImage.FocusOptions.Any(o => o.Value == focus) ? focus : BackgroundImage.DefaultFocus;

        // The video can only be the default if there is one.
        var wantedVideo = defaultBackground == BackgroundKind.Video;
        Band.BackgroundDefault = wantedVideo && Band.BackgroundVideo is not null ? BackgroundKind.Video : BackgroundKind.Picture;
        await db.SaveChangesAsync();
        tenantStore.Invalidate();

        StatusMessage = wantedVideo && Band.BackgroundVideo is null
            ? "Error: there's no video yet, so the site still shows the picture. Everything else was saved."
            : "Background saved.";
        return RedirectToPage();
    }

    /// <summary>The menu bar's lettering: a style and two colours. A colour left at the standard one is stored as null.</summary>
    public async Task<IActionResult> OnPostMenuAsync(MenuStyle menuStyle, string? menuText, string? menuEdge)
    {
        await LoadAsync();
        var text = MenuLettering.CleanColour(menuText);
        var edge = MenuLettering.CleanColour(menuEdge);
        if (!Enum.IsDefined(menuStyle) || (!string.IsNullOrEmpty(menuText) && text is null) || (!string.IsNullOrEmpty(menuEdge) && edge is null))
        {
            StatusMessage = "Error: a colour code should be # followed by six letters or numbers (0-9, a-f), such as #d80086. Nothing was changed.";
            return RedirectToPage();
        }

        Band.MenuStyle = menuStyle;
        Band.MenuTextColour = text == MenuLettering.DefaultText ? null : text;
        Band.MenuEdgeColour = edge == MenuLettering.DefaultEdge ? null : edge;
        await db.SaveChangesAsync();
        tenantStore.Invalidate();

        StatusMessage = "Menu lettering saved.";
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
}
