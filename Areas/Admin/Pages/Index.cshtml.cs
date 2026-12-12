using BobSite.Data;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages;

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
        var ordered = SiteMap.All.Where(d => d.ParentKey is null && d.IsFor(tenant.Current.Slug))
            .SelectMany(d => d.ChildrenOnPage ? [d] : new[] { d }.Concat(SiteMap.ChildrenOf(d.Key)));

        TranslationState StateOf(string pageKey, string culture)
        {
            var forPage = contents.Where(c => c.PageKey == pageKey).ToDictionary(c => c.Culture);
            forPage.TryGetValue(source, out var src);
            forPage.TryGetValue(culture, out var c);
            return TranslationStatus.Of(culture == source, c is { HasText: true }, c?.UpdatedUtc ?? default,
                src?.UpdatedUtc, c?.IsMachineTranslated ?? false);
        }

        // A page's fixed wording (Subscribe: the form's labels and messages) counts towards its language status too.
        var wordings = (await db.PageWordings.AsNoTracking().ToListAsync())
            .Select(w => new { w.PageKey, w.Culture, w.IsMachineTranslated, w.UpdatedUtc, HasText = Wordings.Read(w.TextsJson).Values.Any(v => v.Length > 0) })
            .ToList();

        TranslationState WordingStateOf(string pageKey, string culture)
        {
            var src = wordings.FirstOrDefault(w => w.PageKey == pageKey && w.Culture == source);
            var w = wordings.FirstOrDefault(w => w.PageKey == pageKey && w.Culture == culture);
            return TranslationStatus.Of(culture == source, w is { HasText: true }, w?.UpdatedUtc ?? default,
                src?.UpdatedUtc, w?.IsMachineTranslated ?? false);
        }

        foreach (var def in ordered)
        {
            var keys = def.ChildrenOnPage ? [def.Key, .. SiteMap.ChildrenOf(def.Key).Select(c => c.Key)] : new List<string> { def.Key };
            var hasWording = Wordings.For(def.Key).Count > 0;
            var states = new Dictionary<string, TranslationState>();
            foreach (var culture in Cultures)
            {
                var all = keys.Select(k => StateOf(k, culture));
                if (hasWording) all = all.Append(WordingStateOf(def.Key, culture));
                states[culture] = all.MinBy(Severity);
            }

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
        if (!SiteMap.TryGetForBand(key, tenant.Current.Slug, out var def) || !def.CanDisable) return BadRequest();

        var page = await db.SitePages.FirstOrDefaultAsync(p => p.PageKey == key);
        if (page is null) return NotFound();

        page.IsEnabled = !page.IsEnabled;
        await db.SaveChangesAsync();

        StatusMessage = $"'{def.DefaultTitle}' is now {(page.IsEnabled ? "on" : "off")}.";
        return RedirectToPage();
    }
}
