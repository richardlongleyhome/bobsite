using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>
/// A page's fixed wording in one language: the words around a form, such as its labels, button and messages
/// (the strings are listed in <see cref="Site.Wordings"/>). A string that is missing or empty falls back to
/// the default language, then to the built-in English.
/// </summary>
public class PageWording : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    [MaxLength(50)]
    public required string PageKey { get; set; }

    [MaxLength(20)]
    public required string Culture { get; set; }

    /// <summary>JSON object: wording key → text.</summary>
    public string TextsJson { get; set; } = "{}";

    /// <summary>True when produced by automatic translation and not since edited by hand.</summary>
    public bool IsMachineTranslated { get; set; }

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
