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
            .Select(c => new { c.PageKey, c.Culture, c.Title, c.IsMachineTranslated, c.UpdatedUtc, HasText = c.Title != "" })
            .ToListAsync();

        // Parents first, each followed by its children. A toggle group's sub-pages (Live Shows: Upcoming, Past) are edited with the group,
        // so they get no row of their own; their titles (the toggle's labels) count towards the group's language status.
        var ordered = SiteMap.All.Where(d => d.ParentKey is null)
            .SelectMany(d => d.ChildrenAsToggle ? [d] : new[] { d }.Concat(SiteMap.ChildrenOf(d.Key)));

        TranslationState StateOf(string pageKey, string culture)
        {
            var forPage = contents.Where(c => c.PageKey == pageKey).ToDictionary(c => c.Culture);
            forPage.TryGetValue(source, out var src);
            return culture == source ? TranslationState.Source
                : !forPage.TryGetValue(culture, out var c) || !c.HasText ? TranslationState.Missing
                : src is not null && c.UpdatedUtc < src.UpdatedUtc ? TranslationState.Outdated
                : c.IsMachineTranslated ? TranslationState.Machine
                : TranslationState.Manual;
        }

        foreach (var def in ordered)
        {
            var keys = def.ChildrenAsToggle ? [def.Key, .. SiteMap.ChildrenOf(def.Key).Select(c => c.Key)] : new List<string> { def.Key };
            var states = new Dictionary<string, TranslationState>();
            foreach (var culture in Cultures)
                states[culture] = keys.Select(k => StateOf(k, culture)).MinBy(Severity);

            var main = contents.FirstOrDefault(c => c.PageKey == def.Key && c.Culture == source);

            Rows.Add(new PageRow(
                def,
                pages.TryGetValue(def.Key, out var p) && p.IsEnabled,
                main?.Title is { Length: > 0 } t ? t : def.DefaultTitle,
                states));
        }
    }

    /// <summary>Lower is worse: when one row covers several titles, it shows the one most in need of attention.</summary>
    private static int Severity(TranslationState s) => s switch
    {
        TranslationState.Missing => 0,
        TranslationState.Outdated => 1,
        TranslationState.Machine => 2,
        TranslationState.Manual => 3,
        _ => 4,
    };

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
