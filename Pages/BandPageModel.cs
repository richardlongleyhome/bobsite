using BobSite.Services;
using BobSite.Site;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BobSite.Pages;

/// <summary>
/// Base for every public content page: returns 404 if the band has switched the page off,
/// otherwise loads its content in the visitor's language.
/// Later phases add page-specific data in the derived classes (override <see cref="LoadAsync"/>).
/// </summary>
public abstract class BandPageModel(SiteContentService siteContent) : PageModel
{
    protected SiteContentService SiteContent { get; } = siteContent;

    public abstract string PageKey { get; }

    public PageView PageText { get; private set; } = default!;

    /// <summary>The page's entries (built with the admin page editor), sorted and filtered for display.</summary>
    public EntryListView Entries { get; private set; } = new([], false);

    public async Task<IActionResult> OnGetAsync() =>
        await LoadPageAsync() ? Page() : NotFound();

    /// <summary>Loads the page for display (also used by pages with forms, after a post).</summary>
    /// <returns>False if the band has switched the page off.</returns>
    protected async Task<bool> LoadPageAsync()
    {
        if (!await SiteContent.IsEnabledAsync(PageKey))
            return false;

        PageText = await SiteContent.GetPageAsync(PageKey);
        Entries = await SiteContent.GetEntriesAsync(SiteMap.Get(PageKey));
        ViewData["Title"] = PageText.Title;
        ViewData["PageKey"] = PageKey;

        await LoadAsync();
        return true;
    }

    protected virtual Task LoadAsync() => Task.CompletedTask;
}

/// <summary>Menu group (Live Shows, Shop): redirects to its first enabled sub-page.</summary>
public abstract class GroupPageModel(SiteContentService siteContent) : PageModel
{
    public abstract string GroupKey { get; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await siteContent.IsEnabledAsync(GroupKey))
            return NotFound();

        var first = await siteContent.GetFirstEnabledChildAsync(GroupKey);
        return first is null ? NotFound() : RedirectToPage(first.RazorPage);
    }
}
