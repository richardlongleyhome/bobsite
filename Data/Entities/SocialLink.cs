using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>
/// A band's social media icon (see Site/SocialPlatforms.cs), shown in the footer of every page.
/// One row per band and platform; no row means the icon is hidden.
/// </summary>
public class SocialLink : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    /// <summary>Key of a <see cref="Site.SocialPlatform"/>, e.g. "instagram".</summary>
    [MaxLength(30)]
    public required string Platform { get; set; }

    /// <summary>The band's page on that site; null if not entered yet (a shown icon then links to the home page).</summary>
    [MaxLength(1000)]
    public string? Url { get; set; }

    /// <summary>Whether the icon appears on the site.</summary>
    public bool IsVisible { get; set; }
}
