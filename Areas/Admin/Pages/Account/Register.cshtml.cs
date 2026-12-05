using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Infrastructure;
using BobSite.Services;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Account;

/// <summary>
/// Hidden registration page. Only reachable with a valid, unused invite code for this band;
/// anything else gets a plain 404 so the page's existence isn't revealed.
/// </summary>
[EnableRateLimiting(RateLimits.Auth)]
public class RegisterModel(
    AppDbContext db,
    InviteService invites,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ITenantContext tenant,
    ILogger<RegisterModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? Code { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    /// <summary>Set when the invite was issued for a specific email address.</summary>
    public string? LockedEmail { get; private set; }

    public class InputModel
    {
        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = "";

        [StringLength(100), Display(Name = "Display name")]
        public string? DisplayName { get; set; }

        [Required, DataType(DataType.Password), StringLength(200, MinimumLength = 12)]
        public string Password { get; set; } = "";

        [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "The passwords do not match."), Display(Name = "Confirm password")]
        public string ConfirmPassword { get; set; } = "";
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var invite = await invites.FindUsableAsync(Code);
        if (invite is null) return NotFound();

        LockedEmail = invite.Email;
        Input.Email = invite.Email ?? "";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var invite = await invites.FindUsableAsync(Code);
        if (invite is null) return NotFound();

        LockedEmail = invite.Email;
        if (invite.Email is not null) Input.Email = invite.Email;

        if (!ModelState.IsValid) return Page();

        // Claim the invite atomically first so the same link can't be used twice concurrently.
        var claimed = await db.RegistrationInvites
            .Where(i => i.Id == invite.Id && i.UsedUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedUtc, DateTime.UtcNow));
        if (claimed == 0) return NotFound();

        var user = new ApplicationUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            EmailConfirmed = true, // the invite link proves possession for our purposes
            BandId = tenant.Current.BandId,
            DisplayName = string.IsNullOrWhiteSpace(Input.DisplayName) ? null : Input.DisplayName.Trim(),
        };

        var result = await userManager.CreateAsync(user, Input.Password);
        if (!result.Succeeded)
        {
            // Release the invite so they can try again.
            await db.RegistrationInvites.Where(i => i.Id == invite.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedUtc, (DateTime?)null));

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return Page();
        }

        await db.RegistrationInvites.Where(i => i.Id == invite.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.UsedByUserId, user.Id));

        logger.LogInformation("Admin {UserId} registered for band {BandId} via invite {InviteId}", user.Id, user.BandId, invite.Id);
        await signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToPage("/Index", new { area = "Admin" });
    }
}
