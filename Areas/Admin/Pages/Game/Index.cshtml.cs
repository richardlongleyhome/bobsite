using BobSite.Data;
using BobSite.Services;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Game;

/// <summary>
/// The Game page (Rumkicks only) in the admin: switch it on or off, and delete leaderboard lines (an unsuitable name, say).
/// It has no content or translations.
/// </summary>
public class IndexModel(AppDbContext db, ITenantContext tenant, GameScoreService scores) : PageModel
{
    public bool IsEnabled { get; private set; }
    public IReadOnlyList<GameScoreView> Board { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    private bool BandHasGame => SiteMap.Get(PageKeys.Game).IsFor(tenant.Current.Slug);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!BandHasGame) return NotFound();
        ViewData["AdminSection"] = "pages";

        IsEnabled = await db.SitePages.AsNoTracking().Where(p => p.PageKey == PageKeys.Game).Select(p => p.IsEnabled).FirstOrDefaultAsync();
        Board = await scores.GetTopAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostToggleAsync()
    {
        if (!BandHasGame) return NotFound();
        var page = await db.SitePages.FirstOrDefaultAsync(p => p.PageKey == PageKeys.Game);
        if (page is null) return NotFound();

        page.IsEnabled = !page.IsEnabled;
        await db.SaveChangesAsync();
        StatusMessage = page.IsEnabled ? "The Game page is now on." : "The Game page is now off: it's gone from the menu.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (!BandHasGame) return NotFound();
        var deleted = await scores.DeleteAsync(id);
        StatusMessage = deleted is null
            ? "Error: that score is no longer on the leaderboard."
            : $"Deleted {deleted.Name} ({deleted.Score}) from the leaderboard.";
        return RedirectToPage();
    }
}
