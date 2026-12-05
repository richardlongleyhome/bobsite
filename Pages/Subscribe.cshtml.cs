using System.ComponentModel.DataAnnotations;
using BobSite.Infrastructure;
using BobSite.Services;
using BobSite.Site;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BobSite.Pages;

/// <summary>Mailing list sign-up: the visitor chooses which pages' additions to hear about, and gives their email.</summary>
[EnableRateLimiting(RateLimits.PublicForms)]
public class SubscribeModel(SiteContentService siteContent, MailingListService mailingList) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.Subscribe;

    public IReadOnlyList<SubscribeTopic> Topics { get; private set; } = [];

    [BindProperty]
    [Required(ErrorMessage = "Please enter your email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(MailingListService.EmailMaxLength)]
    public string? Email { get; set; }

    [BindProperty]
    public List<string> Pages { get; set; } = [];

    /// <summary>Hidden from people; spam bots fill it in. A filled-in value means the post is quietly ignored.</summary>
    [BindProperty]
    public string? Website { get; set; }

    [TempData]
    public bool Subscribed { get; set; }

    protected override async Task LoadAsync() => Topics = await mailingList.GetTopicsAsync();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadPageAsync())
            return NotFound();

        if (!string.IsNullOrEmpty(Website))
        {
            // Look exactly like a success, so the bot learns nothing.
            Subscribed = true;
            return RedirectToPage();
        }

        if (Pages.Count == 0)
            ModelState.AddModelError(nameof(Pages), "Please tick at least one page.");

        if (!ModelState.IsValid)
            return Page();

        if (!await mailingList.SubscribeAsync(Email!, Pages))
        {
            // The ticked pages were switched off (or never existed) while the form was open.
            ModelState.AddModelError(nameof(Pages), "Please tick at least one page.");
            return Page();
        }

        // Redirect so a refresh doesn't post again. The thank-you message is the same whether or not
        // the address was already on the list, so the form can't be used to find out who has subscribed.
        Subscribed = true;
        return RedirectToPage();
    }
}
