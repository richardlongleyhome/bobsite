using System.Globalization;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services;

public sealed record PageView(string Key, string Title, string BodyHtml, string Culture);

public sealed record MenuItem(string Key, string Title, string RazorPage, IReadOnlyList<MenuItem> Children);

public sealed record ShopLinkView(int Id, string Label, string Description, string Url);

/// <summary>
/// Reads public-facing content for the current band, in the visitor's language,
/// falling back to the band's default language. Scoped (one per request).
/// </summary>
public sealed class SiteContentService(AppDbContext db, ITenantContext tenant)
{
    private Dictionary<string, SitePage>? _pages;
    private Dictionary<string, string>? _titles;

    private static string CurrentCulture => CultureInfo.CurrentUICulture.Name;

    /// <summary>True if the page and (for sub-pages) its parent group are switched on.</summary>
    public async Task<bool> IsEnabledAsync(string key)
    {
        var pages = await GetPagesAsync();
        if (!pages.TryGetValue(key, out var page) || !page.IsEnabled) return false;

        var def = SiteMap.Get(key);
        return def.ParentKey is null || await IsEnabledAsync(def.ParentKey);
    }

    public async Task<PageView> GetPageAsync(string key)
    {
        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;

        var rows = await db.PageContents.AsNoTracking()
            .Where(c => c.PageKey == key && (c.Culture == culture || c.Culture == fallback))
            .ToListAsync();

        var row = rows.FirstOrDefault(r => r.Culture == culture && HasText(r))
                  ?? rows.FirstOrDefault(r => r.Culture == fallback);

        return new PageView(
            key,
            row is { Title.Length: > 0 } ? row.Title : SiteMap.Get(key).DefaultTitle,
            row?.BodyHtml ?? "",
            row?.Culture ?? fallback);
    }

    public async Task<string> GetTitleAsync(string key)
    {
        var titles = await GetTitlesAsync();
        return titles.TryGetValue(key, out var t) ? t : SiteMap.Get(key).DefaultTitle;
    }

    /// <summary>The enabled pages as a menu tree, ordered, with translated titles.</summary>
    public async Task<IReadOnlyList<MenuItem>> GetMenuAsync()
    {
        var pages = await GetPagesAsync();
        var titles = await GetTitlesAsync();

        int Order(PageDefinition d) => pages.TryGetValue(d.Key, out var p) ? p.SortOrder : d.DefaultOrder;
        bool Enabled(PageDefinition d) => pages.TryGetValue(d.Key, out var p) && p.IsEnabled;
        string Title(PageDefinition d) => titles.TryGetValue(d.Key, out var t) ? t : d.DefaultTitle;

        var menu = new List<MenuItem>();
        foreach (var def in SiteMap.All.Where(d => d.ParentKey is null && Enabled(d)).OrderBy(Order))
        {
            var children = SiteMap.ChildrenOf(def.Key)
                .Where(Enabled)
                .OrderBy(Order)
                .Select(c => new MenuItem(c.Key, Title(c), c.RazorPage, []))
                .ToList();

            // A group with nothing switched on underneath it is hidden.
            if (def.IsGroup && children.Count == 0) continue;

            menu.Add(new MenuItem(def.Key, Title(def), def.RazorPage, children));
        }
        return menu;
    }

    /// <summary>First enabled child page of a group, for the group's redirect.</summary>
    public async Task<PageDefinition?> GetFirstEnabledChildAsync(string groupKey)
    {
        var pages = await GetPagesAsync();
        return SiteMap.ChildrenOf(groupKey)
            .Where(d => pages.TryGetValue(d.Key, out var p) && p.IsEnabled)
            .OrderBy(d => pages[d.Key].SortOrder)
            .FirstOrDefault();
    }

    public async Task<IReadOnlyList<ShopLinkView>> GetShopLinksAsync(ShopCategory category)
    {
        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;

        var links = await db.ShopLinks.AsNoTracking()
            .Where(l => l.Category == category && l.IsEnabled)
            .OrderBy(l => l.SortOrder).ThenBy(l => l.Id)
            .Select(l => new
            {
                l.Id,
                l.Url,
                Translations = l.Translations.Where(t => t.Culture == culture || t.Culture == fallback).ToList(),
            })
            .ToListAsync();

        return links.Select(l =>
        {
            var t = l.Translations.FirstOrDefault(x => x.Culture == culture && x.Label.Length > 0)
                    ?? l.Translations.FirstOrDefault(x => x.Culture == fallback);
            return new ShopLinkView(l.Id, t?.Label is { Length: > 0 } label ? label : l.Url, t?.Description ?? "", l.Url);
        }).ToList();
    }

    private async Task<Dictionary<string, SitePage>> GetPagesAsync() =>
        _pages ??= await db.SitePages.AsNoTracking().ToDictionaryAsync(p => p.PageKey);

    private async Task<Dictionary<string, string>> GetTitlesAsync()
    {
        if (_titles is not null) return _titles;

        var culture = CurrentCulture;
        var fallback = tenant.Current.DefaultCulture;
        var rows = await db.PageContents.AsNoTracking()
            .Where(c => c.Culture == culture || c.Culture == fallback)
            .Select(c => new { c.PageKey, c.Culture, c.Title })
            .ToListAsync();

        _titles = rows
            .Where(r => r.Title.Length > 0)
            .GroupBy(r => r.PageKey)
            .ToDictionary(g => g.Key, g => (g.FirstOrDefault(r => r.Culture == culture) ?? g.First()).Title);
        return _titles;
    }

    private static bool HasText(PageContent c) => c.Title.Length > 0 || c.BodyHtml.Length > 0;
}
