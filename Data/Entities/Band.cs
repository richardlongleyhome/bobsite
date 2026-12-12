using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>A tenant: one band, served on its own domain(s).</summary>
public class Band
{
    public int Id { get; set; }

    [MaxLength(200)]
    public required string Name { get; set; }

    /// <summary>Short url-safe identifier, used for folders such as /bands/{slug}/.</summary>
    [MaxLength(100)]
    public required string Slug { get; set; }

    /// <summary>Culture that content is authored in, and the fallback for missing translations.</summary>
    [MaxLength(20)]
    public string DefaultCulture { get; set; } = "en";

    /// <summary>Landscape background (desktop/tablet). Site-relative path or https URL.</summary>
    [MaxLength(500)]
    public string? BackgroundLandscape { get; set; }

    /// <summary>Portrait background (phone). Site-relative path or https URL.</summary>
    [MaxLength(500)]
    public string? BackgroundPortrait { get; set; }

    /// <summary>How dark the black layer over the background is, in percent (see <see cref="Infrastructure.BackgroundImage"/>).</summary>
    public int BackgroundDarkness { get; set; } = Infrastructure.BackgroundImage.DefaultDarkness;

    /// <summary>Which part of the picture stays in view when the screen crops it: 0 = top, 50 = middle, 100 = bottom.</summary>
    public int BackgroundFocus { get; set; } = Infrastructure.BackgroundImage.DefaultFocus;

    /// <summary>Silent looping background video (MP4), used on every screen. Site-relative path; null = none.</summary>
    [MaxLength(500)]
    public string? BackgroundVideo { get; set; }

    /// <summary>What the site shows behind its pages unless a page chooses otherwise: the picture or the video.</summary>
    public BackgroundKind BackgroundDefault { get; set; } = BackgroundKind.Picture;

    /// <summary>Font for entry text that has no font of its own (one of <see cref="Services.Entries.TextStyles.Fonts"/>). Null = the site's standard font.</summary>
    [MaxLength(200)]
    public string? DefaultFont { get; set; }

    /// <summary>Logo shown on the home page in place of the title (a PNG keeps its transparent background). Site-relative path or https URL; null = show the title.</summary>
    [MaxLength(500)]
    public string? Logo { get; set; }

    /// <summary>How the menu bar's lettering is drawn (see <see cref="Infrastructure.MenuLettering"/>).</summary>
    public MenuStyle MenuStyle { get; set; } = MenuStyle.Plain;

    /// <summary>Colour of the menu's letters, as #rrggbb. Null = the standard colour.</summary>
    [MaxLength(7)]
    public string? MenuTextColour { get; set; }

    /// <summary>The menu's second colour (#rrggbb): the outline, shadow or glow, or in the plain style the hover and current-page colour. Null = the standard colour.</summary>
    [MaxLength(7)]
    public string? MenuEdgeColour { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public List<BandDomain> Domains { get; set; } = [];
    public List<BandLanguage> Languages { get; set; } = [];
}

/// <summary>A host name that serves a band, e.g. rumkicks.com, www.rumkicks.com.</summary>
public class BandDomain
{
    public int Id { get; set; }
    public int BandId { get; set; }
    public Band? Band { get; set; }

    [MaxLength(253)]
    public required string HostName { get; set; }
}

/// <summary>A language offered on a band's site.</summary>
public class BandLanguage : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    [MaxLength(20)]
    public required string Culture { get; set; }

    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>The kinds of background the site has (Settings). The picture also stands in for the video while it loads.</summary>
public enum BackgroundKind
{
    Picture = 0,
    Video = 1,
}

/// <summary>The styles for the menu bar's lettering (Settings → Menu lettering).</summary>
public enum MenuStyle
{
    Plain = 0,
    Shadow = 1,
    Outline = 2,
    OutlineShadow = 3,
    Glow = 4,
}
