using System.ComponentModel.DataAnnotations;
using BobSite.Data.Entities;
using BobSite.Infrastructure;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace BobSite.Areas.Admin.Pages.Account;

[EnableRateLimiting(RateLimits.Auth)]
public class LoginModel(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ITenantContext tenant,
    ILogger<LoginModel> logger) : PageModel
{
    private static readonly ApplicationUser DummyUser = new();

    /// <summary>A hash of a random password, made once with the same hasher (and so the same cost) as real accounts.</summary>
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<ApplicationUser>().HashPassword(DummyUser, Guid.NewGuid().ToString()));

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = "";

        [Required, DataType(DataType.Password), StringLength(200)]
        public string Password { get; set; } = "";
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        const string genericError = "Invalid email or password.";
        var user = await userManager.FindByEmailAsync(Input.Email);

        // Users can only sign in on their own band's site. Same message either way, so
        // the form doesn't reveal which emails exist or which band they belong to.
        if (user is null || user.BandId != tenant.Current.BandId)
        {
            // Check the password against a dummy hash anyway, so this answer takes as long as a real
            // check and the response time doesn't reveal whether the email has an account.
            userManager.PasswordHasher.VerifyHashedPassword(DummyUser, DummyHash.Value, Input.Password);
            ModelState.AddModelError(string.Empty, genericError);
            return Page();
        }

        var result = await signInManager.PasswordSignInAsync(user, Input.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            logger.LogInformation("Admin {UserId} signed in to band {BandId}", user.Id, user.BandId);
            return LocalRedirect(Url.IsLocalUrl(ReturnUrl) ? ReturnUrl! : Url.Page("/Index", new { area = "Admin" })!);
        }

        if (result.IsLockedOut)
        {
            logger.LogWarning("Admin account {UserId} locked out", user.Id);
            ModelState.AddModelError(string.Empty, "Too many failed attempts. Try again in 15 minutes.");
            return Page();
        }

        ModelState.AddModelError(string.Empty, genericError);
        return Page();
    }
}
