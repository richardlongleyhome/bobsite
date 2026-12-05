using BobSite.Services;
using BobSite.Site;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BobSite.Areas.Admin.Pages.Subscribers;

/// <summary>Who has signed up on the public Subscribe page, and for which pages.</summary>
public class IndexModel(MailingListService mailingList, SiteContentService siteContent) : PageModel
{
    public IReadOnlyList<SubscriberView> Subscribers { get; private set; } = [];

    /// <summary>Page key → title, for every page anyone has subscribed to.</summary>
    public Dictionary<string, string> PageTitles { get; private set; } = [];

    /// <summary>Page key → number of subscribers, in site map order.</summary>
    public List<(string Title, int Count)> Totals { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        ViewData["AdminSection"] = "subscribers";
        Subscribers = await mailingList.GetAllAsync();

        foreach (var key in Subscribers.SelectMany(s => s.PageKeys).Distinct().Where(k => SiteMap.TryGet(k, out _)))
            PageTitles[key] = await siteContent.GetTitleAsync(key);

        Totals = SiteMap.All
            .Where(d => PageTitles.ContainsKey(d.Key))
            .Select(d => (PageTitles[d.Key], Subscribers.Count(s => s.PageKeys.Contains(d.Key))))
            .ToList();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var email = await mailingList.DeleteAsync(id);
        StatusMessage = email is null ? "Error: that subscriber wasn't found." : $"{email} was removed from the mailing list.";
        return RedirectToPage();
    }
}
