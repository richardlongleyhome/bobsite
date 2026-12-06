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

    /// <summary>How the page's entries are ordered. Null means the page's default from the site map.</summary>
    public EntrySortMode? EntrySort { get; set; }

    /// <summary>Font for this page's entry text that has no font of its own. Null means the band's default font (Settings).</summary>
    [MaxLength(200)]
    public string? DefaultFont { get; set; }
}

/// <summary>
/// The title (heading and menu label) of a page in one language. One row per band + page + culture.
/// The row in the band's default culture is the source for translations.
/// The body of a page is made of <see cref="PageEntry"/> rows.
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

    /// <summary>True when produced by automatic translation and not since edited by hand.</summary>
    public bool IsMachineTranslated { get; set; }

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
