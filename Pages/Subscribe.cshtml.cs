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

    /// <summary>The form's labels, button and messages in the visitor's language (written by the band in the admin).</summary>
    public WordingView Wording { get; private set; } = new(new Dictionary<string, string>());

    // Checked in OnPostAsync rather than with validation attributes, so the error messages can be in the visitor's language.
    [BindProperty]
    public string? Email { get; set; }

    [BindProperty]
    public List<string> Pages { get; set; } = [];

    /// <summary>Hidden from people; spam bots fill it in. A filled-in value means the post is quietly ignored.</summary>
    [BindProperty]
    public string? Website { get; set; }

    [TempData]
    public bool Subscribed { get; set; }

    protected override async Task LoadAsync()
    {
        Topics = await mailingList.GetTopicsAsync();
        Wording = await SiteContent.GetWordingAsync(PageKey);
    }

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
            ModelState.AddModelError(nameof(Pages), Wording[Wordings.Subscribe.TickAPage]);

        var email = Email?.Trim();
        if (string.IsNullOrEmpty(email))
            ModelState.AddModelError(nameof(Email), Wording[Wordings.Subscribe.EmailMissing]);
        else if (email.Length > MailingListService.EmailMaxLength || !new EmailAddressAttribute().IsValid(email))
            ModelState.AddModelError(nameof(Email), Wording[Wordings.Subscribe.EmailInvalid]);

        if (!ModelState.IsValid)
            return Page();

        if (!await mailingList.SubscribeAsync(email!, Pages))
        {
            // The ticked pages were switched off (or never existed) while the form was open.
            ModelState.AddModelError(nameof(Pages), Wording[Wordings.Subscribe.TickAPage]);
            return Page();
        }

        // Redirect so a refresh doesn't post again. The thank-you message is the same whether or not
        // the address was already on the list, so the form can't be used to find out who has subscribed.
        Subscribed = true;
        return RedirectToPage();
    }
}
