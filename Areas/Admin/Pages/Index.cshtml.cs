using BobSite.Data;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages;

public enum TranslationState { Missing, Manual, Machine, Outdated, Source }

/// <summary>Dashboard: every page, its on/off switch, and translation status per language.</summary>
public class IndexModel(AppDbContext db, ITenantContext tenant) : PageModel
{
    public record PageRow(PageDefinition Definition, bool IsEnabled, string Title, IReadOnlyDictionary<string, TranslationState> Languages);

    public List<PageRow> Rows { get; } = [];
    public IReadOnlyList<string> Cultures => tenant.Current.Cultures;

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        ViewData["AdminSection"] = "pages";
        var source = tenant.Current.DefaultCulture;

        var pages = await db.SitePages.AsNoTracking().ToDictionaryAsync(p => p.PageKey);
        var contents = await db.PageContents.AsNoTracking()
            .Select(c => new { c.PageKey, c.Culture, c.Title, c.IsMachineTranslated, c.UpdatedUtc, HasText = c.Title != "" || c.BodyHtml != "" })
            .ToListAsync();

        // Parents first, each followed by its children.
        var ordered = SiteMap.All.Where(d => d.ParentKey is null)
            .SelectMany(d => new[] { d }.Concat(SiteMap.ChildrenOf(d.Key)));

        foreach (var def in ordered)
        {
            var forPage = contents.Where(c => c.PageKey == def.Key).ToDictionary(c => c.Culture);
            forPage.TryGetValue(source, out var src);

            var states = new Dictionary<string, TranslationState>();
            foreach (var culture in Cultures)
            {
                states[culture] = culture == source ? TranslationState.Source
                    : !forPage.TryGetValue(culture, out var c) || !c.HasText ? TranslationState.Missing
                    : src is not null && c.UpdatedUtc < src.UpdatedUtc ? TranslationState.Outdated
                    : c.IsMachineTranslated ? TranslationState.Machine
                    : TranslationState.Manual;
            }

            Rows.Add(new PageRow(
                def,
                pages.TryGetValue(def.Key, out var p) && p.IsEnabled,
                src?.Title is { Length: > 0 } t ? t : def.DefaultTitle,
                states));
        }
    }

    public async Task<IActionResult> OnPostToggleAsync(string key)
    {
        if (!SiteMap.TryGet(key, out var def) || !def.CanDisable) return BadRequest();

        var page = await db.SitePages.FirstOrDefaultAsync(p => p.PageKey == key);
        if (page is null) return NotFound();

        page.IsEnabled = !page.IsEnabled;
        await db.SaveChangesAsync();

        StatusMessage = $"'{def.DefaultTitle}' is now {(page.IsEnabled ? "on" : "off")}.";
        return RedirectToPage();
    }
}
