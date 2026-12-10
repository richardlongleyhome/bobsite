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

    /// <summary>What this page shows behind it: the site's default, one of the site's backgrounds, or a picture or video of its own.</summary>
    public PageBackgroundMode BackgroundMode { get; set; } = PageBackgroundMode.Site;

    /// <summary>This page's own picture (shown when <see cref="BackgroundMode"/> is OwnPicture). Site-relative path.</summary>
    [MaxLength(500)]
    public string? BackgroundPicture { get; set; }

    /// <summary>This page's own picture for phones (screens taller than they are wide); null = its own picture on every screen.</summary>
    [MaxLength(500)]
    public string? BackgroundPhonePicture { get; set; }

    /// <summary>This page's own video (shown when <see cref="BackgroundMode"/> is OwnVideo). Site-relative path.</summary>
    [MaxLength(500)]
    public string? BackgroundVideo { get; set; }
}

/// <summary>
/// A page's background choice. Its own files are kept when the choice changes, so switching back needs no new upload.
/// Toggle sub-pages (Live Shows: Upcoming, Past) use their group's choice.
/// </summary>
public enum PageBackgroundMode
{
    /// <summary>Whatever the site's default is (Settings).</summary>
    Site = 0,
    SitePicture = 1,
    SiteVideo = 2,
    OwnPicture = 3,
    OwnVideo = 4,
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
