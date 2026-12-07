using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Shop;

/// <summary>
/// Adds, deletes and reorders shop links. There is no screen here: the links are shown and managed in their tiles on the
/// Shop page's admin screen (Content/Edit?key=Shop), whose forms post to these handlers and come back to it.
/// </summary>
public class IndexModel(AppDbContext db, ITenantContext tenant, ContentAdminService contentAdmin) : PageModel
{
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

    /// <summary>The old "Shop links" page: the links are on the Shop page now.</summary>
    public IActionResult OnGet() => BackToShop();

    private RedirectToPageResult BackToShop() => RedirectToPage("/Content/Edit", new { key = PageKeys.Shop });

    public async Task<IActionResult> OnPostAddAsync()
    {
        if (!ContentSanitizer.IsSafeExternalUrl(Input.Url))
            ModelState.AddModelError("Input.Url", "Enter a full https:// address, e.g. https://yourband.bandcamp.com/album/...");
        if (!Enum.IsDefined(Input.Category))
            ModelState.AddModelError("Input.Category", "Choose a category.");

        if (!ModelState.IsValid)
        {
            StatusMessage = "Error: " + string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Distinct());
            return BackToShop();
        }

        var nextOrder = await db.ShopLinks.Where(l => l.Category == Input.Category).Select(l => (int?)l.SortOrder).MaxAsync() ?? 0;
        var link = new ShopLink { Category = Input.Category, Url = Input.Url.Trim(), SortOrder = nextOrder + 10 };
        db.ShopLinks.Add(link);
        await db.SaveChangesAsync();

        await contentAdmin.SaveShopLinkTextAsync(link, tenant.Current.DefaultCulture, Input.Label, null);

        StatusMessage = "Link added. Use its Edit button to add a description or translations.";
        return BackToShop();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var link = await db.ShopLinks.FirstOrDefaultAsync(l => l.Id == id);
        if (link is null) return NotFound();

        db.ShopLinks.Remove(link);
        await db.SaveChangesAsync();
        StatusMessage = "Link deleted.";
        return BackToShop();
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
        return BackToShop();
    }
}
