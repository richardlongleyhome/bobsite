using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>Per-band settings for one of the pages defined in <see cref="Site.SiteMap"/>.</summary>
public class SitePage : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    [MaxLength(50)]
    public required string PageKey { get; set; }

    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>
/// The text of a page in one language. One row per band + page + culture.
/// The row in the band's default culture is the source for translations.
/// </summary>
public class PageContent : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    [MaxLength(50)]
    public required string PageKey { get; set; }

    [MaxLength(20)]
    public required string Culture { get; set; }

    /// <summary>Page heading, also used as the menu label.</summary>
    [MaxLength(200)]
    public string Title { get; set; } = "";

    /// <summary>Sanitised HTML.</summary>
    public string BodyHtml { get; set; } = "";

    /// <summary>True when produced by automatic translation and not since edited by hand.</summary>
    public bool IsMachineTranslated { get; set; }

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
