using System.ComponentModel.DataAnnotations;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Areas.Admin.Pages.Users;

/// <summary>Admin users for this band, and single-use registration invites.</summary>
public class IndexModel(
    AppDbContext db,
    ITenantContext tenant,
    InviteService invites,
    UserManager<ApplicationUser> userManager) : PageModel
{
    public List<ApplicationUser> Users { get; private set; } = [];
    public List<RegistrationInvite> Invites { get; private set; } = [];

    [BindProperty]
    public InviteInput Input { get; set; } = new();

    /// <summary>Shown once, straight after creating an invite. Never stored in plain text.</summary>
    public string? NewInviteLink { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public class InviteInput
    {
        [EmailAddress, StringLength(256), Display(Name = "Email (optional)")]
        public string? Email { get; set; }

        [Range(1, 30), Display(Name = "Valid for (days)")]
        public int Days { get; set; } = 7;
    }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostCreateInviteAsync()
    {
        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        var (_, code) = await invites.CreateAsync(tenant.Current.BandId, Input.Email, TimeSpan.FromDays(Input.Days), userManager.GetUserId(User));
        NewInviteLink = Url.Page("/Account/Register", null, new { area = "Admin", code }, Request.Scheme, Request.Host.Value);

        // Render directly (no redirect) so the link isn't kept in TempData or the URL.
        Input = new InviteInput();
        ModelState.Clear();
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostRevokeAsync(int id)
    {
        var invite = await db.RegistrationInvites.FirstOrDefaultAsync(i => i.Id == id && i.UsedUtc == null);
        if (invite is not null)
        {
            db.RegistrationInvites.Remove(invite);
            await db.SaveChangesAsync();
            StatusMessage = "Invite revoked.";
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteUserAsync(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null || user.BandId != tenant.Current.BandId) return NotFound();
        if (user.Id == userManager.GetUserId(User))
        {
            StatusMessage = "Error: you can't remove your own account.";
            return RedirectToPage();
        }

        var result = await userManager.DeleteAsync(user);
        StatusMessage = result.Succeeded ? $"Removed {user.Email}." : "Error: " + string.Join(" ", result.Errors.Select(e => e.Description));
        return RedirectToPage();
    }

    private async Task LoadAsync()
    {
        ViewData["AdminSection"] = "users";
        var bandId = tenant.Current.BandId;
        Users = await db.Users.AsNoTracking().Where(u => u.BandId == bandId).OrderBy(u => u.Email).ToListAsync();
        Invites = await db.RegistrationInvites.AsNoTracking().OrderByDescending(i => i.CreatedUtc).Take(50).ToListAsync();
    }
}
