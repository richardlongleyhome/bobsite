using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace BobSite.Data.Entities;

/// <summary>
/// An admin user. Each user belongs to exactly one band and can only sign in on that band's site.
/// (Deliberately not IBandScoped: Identity needs to look users up globally to keep emails unique.)
/// </summary>
public class ApplicationUser : IdentityUser
{
    public int BandId { get; set; }
    public Band? Band { get; set; }

    [MaxLength(100)]
    public string? DisplayName { get; set; }
}
