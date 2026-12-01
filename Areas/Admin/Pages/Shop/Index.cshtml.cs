using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Shop;

public class IndexModel(AppDbContext db, ITenantContext tenant, ContentAdminService contentAdmin) : PageModel
{
    public record LinkRow(int Id, ShopCategory Category, string Label, string Url, bool IsEnabled, int SortOrder);

    public List<LinkRow> Links { get; private set; } = [];

    [BindProperty]
    public NewLinkInput Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public class NewLinkInput
    {
        public ShopCategory Category { get; set; }

        [Required, Url, StringLength(1000), Display(Name = "URL")]
        public string Url { get; set; } = "";

        [Required, StringLength(ContentAdminService.LabelMaxLength)]
        public string Label { get; set; } = "";
    }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostAddAsync()
    {
        if (!ContentSanitizer.IsSafeExternalUrl(Input.Url))
            ModelState.AddModelError("Input.Url", "Enter a full https:// address, e.g. https://yourband.bandcamp.com/album/...");
        if (!Enum.IsDefined(Input.Category))
            ModelState.AddModelError("Input.Category", "Choose a category.");

        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        var nextOrder = await db.ShopLinks.Where(l => l.Category == Input.Category).Select(l => (int?)l.SortOrder).MaxAsync() ?? 0;
        var link = new ShopLink { Category = Input.Category, Url = Input.Url.Trim(), SortOrder = nextOrder + 10 };
        db.ShopLinks.Add(link);
        await db.SaveChangesAsync();

        await contentAdmin.SaveShopLinkTextAsync(link, tenant.Current.DefaultCulture, Input.Label, null);

        StatusMessage = "Link added. Add a description and translations below if you like.";
        return RedirectToPage("Edit", new { id = link.Id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var link = await db.ShopLinks.FirstOrDefaultAsync(l => l.Id == id);
        if (link is null) return NotFound();

        db.ShopLinks.Remove(link);
        await db.SaveChangesAsync();
        StatusMessage = "Link deleted.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostMoveAsync(int id, int direction)
    {
        var link = await db.ShopLinks.FirstOrDefaultAsync(l => l.Id == id);
        if (link is null) return NotFound();

        var siblings = await db.ShopLinks.Where(l => l.Category == link.Category).OrderBy(l => l.SortOrder).ThenBy(l => l.Id).ToListAsync();
        var index = siblings.FindIndex(l => l.Id == id);
        var swapWith = index + Math.Sign(direction);
        if (swapWith >= 0 && swapWith < siblings.Count)
        {
            (siblings[index], siblings[swapWith]) = (siblings[swapWith], siblings[index]);
            for (var i = 0; i < siblings.Count; i++) siblings[i].SortOrder = (i + 1) * 10;
            await db.SaveChangesAsync();
        }
        return RedirectToPage();
    }

    private async Task LoadAsync()
    {
        ViewData["AdminSection"] = "shop";
        var culture = tenant.Current.DefaultCulture;
        Links = await db.ShopLinks.AsNoTracking()
            .OrderBy(l => l.Category).ThenBy(l => l.SortOrder).ThenBy(l => l.Id)
            .Select(l => new LinkRow(
                l.Id, l.Category,
                l.Translations.Where(t => t.Culture == culture).Select(t => t.Label).FirstOrDefault() ?? "",
                l.Url, l.IsEnabled, l.SortOrder))
            .ToListAsync();
    }
}
