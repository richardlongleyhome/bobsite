using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

/// <summary>How a page orders its entries.</summary>
public enum EntrySortMode
{
    /// <summary>In the order set by hand; new entries go at the end.</summary>
    Manual = 0,
    PostedNewestFirst = 1,
    PostedOldestFirst = 2,
    ExpiryLatestFirst = 3,
    ExpiryEarliestFirst = 4,
}

public static class EntrySortModeExtensions
{
    public static bool UsesDates(this EntrySortMode mode) => mode != EntrySortMode.Manual;

    public static bool UsesPostedDate(this EntrySortMode mode) =>
        mode is EntrySortMode.PostedNewestFirst or EntrySortMode.PostedOldestFirst;

    public static string Describe(this EntrySortMode mode) => mode switch
    {
        EntrySortMode.Manual => "Manual order",
        EntrySortMode.PostedNewestFirst => "Date posted, newest first",
        EntrySortMode.PostedOldestFirst => "Date posted, oldest first",
        EntrySortMode.ExpiryLatestFirst => "Expiry date, latest first",
        EntrySortMode.ExpiryEarliestFirst => "Expiry date, earliest first",
        _ => mode.ToString(),
    };
}

/// <summary>
/// One entry on a page: a table of rows, each holding one to three items (text or a picture).
/// The structure is stored as JSON in <see cref="LayoutJson"/> (see Services/Entries/EntryLayout.cs);
/// the text of each text item is stored per language in <see cref="PageEntryText"/>.
/// </summary>
public class PageEntry : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    [MaxLength(50)]
    public required string PageKey { get; set; }

    /// <summary>Position when the page is sorted manually.</summary>
    public int SortOrder { get; set; }

    public DateOnly PostedDate { get; set; }

    /// <summary>After this date the entry is hidden (or, for gigs, moves to Past shows).</summary>
    public DateOnly? ExpiryDate { get; set; }

    /// <summary>Rows and items, without the text. Validated by EntryLayout on save.</summary>
    public string LayoutJson { get; set; } = "";

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;

    public List<PageEntryText> Texts { get; set; } = [];

    public bool IsExpired(DateOnly today) => ExpiryDate is { } expiry && expiry < today;
}

/// <summary>The text items of an entry in one language: a JSON object of item id → sanitised HTML.</summary>
public class PageEntryText : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    public int EntryId { get; set; }
    public PageEntry? Entry { get; set; }

    [MaxLength(20)]
    public required string Culture { get; set; }

    public string ContentJson { get; set; } = "{}";

    /// <summary>True when produced by automatic translation and not since edited by hand.</summary>
    public bool IsMachineTranslated { get; set; }

    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>An uploaded picture. The file lives in the band's upload folder and is served at /media/{FileName}.</summary>
public class MediaFile : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    /// <summary>Random name plus extension, e.g. 3f2a....jpg.</summary>
    [MaxLength(64)]
    public required string FileName { get; set; }

    [MaxLength(50)]
    public required string ContentType { get; set; }

    /// <summary>Name of the file on the uploader's computer, for reference only.</summary>
    [MaxLength(255)]
    public string? OriginalName { get; set; }

    public int Width { get; set; }
    public int Height { get; set; }
    public long SizeBytes { get; set; }

    public DateTime UploadedUtc { get; set; } = DateTime.UtcNow;
}
