using BobSite.Services;
using BobSite.Site;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BobSite.Areas.Admin.Pages.Social;

/// <summary>The social media icons in the site footer: whether each is shown, and where it links to.</summary>
public class IndexModel(SocialLinkService socialLinks) : PageModel
{
    [BindProperty]
    public List<SocialLinkInput> Links { get; set; } = [];

    /// <summary>Platform key → validation message.</summary>
    public Dictionary<string, string> Errors { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync()
    {
        ViewData["AdminSection"] = "social";
        Links = await socialLinks.GetAllForEditAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        ViewData["AdminSection"] = "social";
        Errors = await socialLinks.SaveAsync(Links);
        if (Errors.Count > 0)
        {
            // Show the form again as it was submitted, so nothing typed is lost.
            Links = SocialPlatforms.All
                .Select(p => Links.FirstOrDefault(l => l.Platform == p.Key) ?? new SocialLinkInput { Platform = p.Key })
                .ToList();
            return Page();
        }

        StatusMessage = "Social media icons saved.";
        return RedirectToPage();
    }
}
