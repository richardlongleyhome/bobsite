using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BobSite.Services.Entries;

/// <summary>The five row formats offered by the editor.</summary>
public enum RowFormat
{
    /// <summary>One item, full width.</summary>
    One,
    /// <summary>Two items, equal widths.</summary>
    Halves,
    /// <summary>Two items: 1/3 left, 2/3 right.</summary>
    ThirdTwoThirds,
    /// <summary>Two items: 2/3 left, 1/3 right.</summary>
    TwoThirdsThird,
    /// <summary>Three items, equal widths.</summary>
    Thirds,
}

public enum ItemType { Empty, Text, Image, Gallery, Videos }

/// <summary>Structure of an entry: its rows and their items. Text is stored separately per language.</summary>
public sealed class EntryLayout
{
    public List<EntryRow> Rows { get; set; } = [];

    /// <summary>A new entry: one row holding a single item.</summary>
    public static EntryLayout CreateDefault() => new()
    {
        Rows = [new EntryRow { Id = "r1", Format = RowFormat.One, Items = [new EntryItem { Id = "i1", Type = ItemType.Empty }] }],
    };

    /// <summary>A new entry on a page with one permanent entry (Music): one row holding a video grid.</summary>
    public static EntryLayout CreateVideos() => new()
    {
        Rows = [new EntryRow { Id = "r1", Format = RowFormat.One, Items = [new EntryItem { Id = "i1", Type = ItemType.Videos, Videos = [], Align = "center" }] }],
    };

    [JsonIgnore]
    public IEnumerable<EntryItem> Items => Rows.SelectMany(r => r.Items);

    /// <summary>Text items: their HTML is stored per language under the item id.</summary>
    [JsonIgnore]
    public IEnumerable<string> TextItemIds => Items.Where(i => i.Type == ItemType.Text).Select(i => i.Id);

    /// <summary>
    /// Galleries and video grids that can have a heading (those in a one-item row): the plain-text heading is stored per
    /// language under the item id, like text items.
    /// </summary>
    [JsonIgnore]
    public IEnumerable<string> HeadingItemIds => Rows
        .Where(r => r.Format == RowFormat.One)
        .SelectMany(r => r.Items)
        .Where(i => EntryJson.IsWide(i.Type))
        .Select(i => i.Id);

    /// <summary>Every stored picture file the layout uses (pictures, gallery photos and their thumbnails).</summary>
    [JsonIgnore]
    public IEnumerable<string> MediaFileNames => Items.SelectMany(i => i.Type switch
    {
        ItemType.Image when i.Image is not null => [i.Image],
        ItemType.Gallery when i.Photos is not null => i.Photos.Where(p => p is not null).SelectMany(p => new[] { p.Image, p.Thumb }),
        _ => Enumerable.Empty<string>(),
    }).Where(f => !string.IsNullOrEmpty(f)).Distinct();
}

public sealed class EntryRow
{
    public string Id { get; set; } = "";
    public RowFormat Format { get; set; }
    public List<EntryItem> Items { get; set; } = [];
}

public sealed class EntryItem
{
    public string Id { get; set; } = "";
    public ItemType Type { get; set; }

    /// <summary>Image items: file name of a <see cref="Data.Entities.MediaFile"/> of this band.</summary>
    public string? Image { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string? Alt { get; set; }

    /// <summary>Image items: optional https link the picture opens (in a new tab).</summary>
    public string? Link { get; set; }

    /// <summary>Gallery items: the photos, in order.</summary>
    public List<GalleryPhoto>? Photos { get; set; }

    /// <summary>Video items: the YouTube videos, in order.</summary>
    public List<VideoLink>? Videos { get; set; }

    /// <summary>Gallery and video items in a one-item row: how the heading is aligned ("left", "center" or "right").</summary>
    public string? Align { get; set; }

    /// <summary>Gallery headings: colour, font stack and size for the whole heading (shared by all languages); null = the site's.</summary>
    public string? HeadingColor { get; set; }
    public string? HeadingFont { get; set; }
    public string? HeadingSize { get; set; }
}

/// <summary>A YouTube video in a video grid. Visitors see its thumbnail, and it plays on the page when clicked.</summary>
public sealed class VideoLink
{
    /// <summary>The 11-character YouTube video id (checked on save, so it is safe in URLs).</summary>
    public string YouTubeId { get; set; } = "";

    /// <summary>Shown under the thumbnail; the same in every language. Filled in from YouTube when added, and editable.</summary>
    public string? Title { get; set; }
}

/// <summary>A photo in a gallery: the full picture, plus a small copy for the grid (both made in the browser).</summary>
public sealed class GalleryPhoto
{
    public string Image { get; set; } = "";
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string Thumb { get; set; } = "";
    public string? Alt { get; set; }
}

public static partial class EntryJson
{
    public const int MaxRows = 50;
    public const int MaxAltLength = 300;
    public const int MaxTextItemLength = 50_000;
    public const int MaxGalleryPhotos = 200;
    public const int MaxVideos = 100;
    public const int MaxVideoTitleLength = 200;
    public const int MaxHeadingLength = 200;
    public static readonly string[] Alignments = ["left", "center", "right"];

    /// <summary>
    /// Galleries and video grids take room, so they go only in a one-item row or in the 2/3 part of a 1/3 + 2/3 row.
    /// (The editor applies the same rule: GALLERY_SLOT in entry-editor.js.)
    /// </summary>
    /// <summary>Galleries and video grids: items that need room (see <see cref="GalleryAllowed"/>) and can have a heading.</summary>
    public static bool IsWide(ItemType type) => type is ItemType.Gallery or ItemType.Videos;

    /// <summary>A YouTube video id: 11 letters, digits, - or _.</summary>
    public static bool IsYouTubeId(string? id) => id is not null && YouTubeIdRegex().IsMatch(id);

    public static bool GalleryAllowed(RowFormat format, int index) => (format, index) switch
    {
        (RowFormat.One, 0) => true,
        (RowFormat.ThirdTwoThirds, 1) => true,
        (RowFormat.TwoThirdsThird, 0) => true,
        _ => false,
    };

    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 16,
    };

    public static int ItemCount(RowFormat format) => format switch
    {
        RowFormat.One => 1,
        RowFormat.Halves or RowFormat.ThirdTwoThirds or RowFormat.TwoThirdsThird => 2,
        RowFormat.Thirds => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(format)),
    };

    /// <summary>CSS class suffix for a row format (entry-row-{name}), shared by the site and the editor.</summary>
    public static string CssName(RowFormat format) => format switch
    {
        RowFormat.One => "one",
        RowFormat.Halves => "halves",
        RowFormat.ThirdTwoThirds => "third-twothirds",
        RowFormat.TwoThirdsThird => "twothirds-third",
        RowFormat.Thirds => "thirds",
        _ => "one",
    };

    public static string Serialize(EntryLayout layout) => JsonSerializer.Serialize(layout, Options);

    public static string Serialize(IReadOnlyDictionary<string, string> texts) => JsonSerializer.Serialize(texts, Options);

    /// <summary>
    /// False if any of the entry's stored JSON (layout, or a language's texts) can't be read. Stored JSON is validated on save,
    /// so this means the data was damaged. Check it before showing an entry in the editor: the readers below would show a
    /// damaged entry as empty, and saving that would overwrite whatever could still be recovered.
    /// </summary>
    public static bool IsReadable(BobSite.Data.Entities.PageEntry entry) =>
        CanRead<EntryLayout>(entry.LayoutJson) && entry.Texts.All(t => CanRead<Dictionary<string, string>>(t.ContentJson));

    private static bool CanRead<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return true;
        try { JsonSerializer.Deserialize<T>(json, Options); return true; }
        catch (JsonException) { return false; }
    }

    /// <summary>Reads stored layout JSON. A failure means damaged data (see <see cref="IsReadable"/>): falls back to empty.</summary>
    public static EntryLayout DeserializeLayout(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new EntryLayout();
        try { return JsonSerializer.Deserialize<EntryLayout>(json, Options) ?? new EntryLayout(); }
        catch (JsonException) { return new EntryLayout(); }
    }

    public static Dictionary<string, string> DeserializeTexts(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json, Options) ?? []; }
        catch (JsonException) { return []; }
    }

    /// <summary>
    /// Checks a layout posted by the editor and normalises it. Returns an error message, or null if valid.
    /// <paramref name="mediaExists"/> confirms an image file name belongs to this band.
    /// </summary>
    public static string? Validate(EntryLayout layout, Func<string, bool> mediaExists)
    {
        if (layout.Rows.Count == 0) return "An entry needs at least one row.";
        if (layout.Rows.Count > MaxRows) return $"An entry can have at most {MaxRows} rows.";

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in layout.Rows)
        {
            if (!IdRegex().IsMatch(row.Id ?? "") || !ids.Add(row.Id!)) return "Invalid row id.";
            if (!Enum.IsDefined(row.Format)) return "Invalid row format.";
            if (row.Items.Count != ItemCount(row.Format)) return "A row has the wrong number of items for its format.";

            for (var index = 0; index < row.Items.Count; index++)
            {
                var item = row.Items[index];
                if (!IdRegex().IsMatch(item.Id ?? "") || !ids.Add(item.Id!)) return "Invalid item id.";
                if (!Enum.IsDefined(item.Type)) return "Invalid item type.";

                if (!IsWide(item.Type) || row.Format != RowFormat.One)
                {
                    item.HeadingColor = null; item.HeadingFont = null; item.HeadingSize = null;
                }
                else
                {
                    // Same allow-lists as styled text, so the values can go straight into a style attribute.
                    item.HeadingColor = string.IsNullOrWhiteSpace(item.HeadingColor) ? null : ContentSanitizer.MatchColor(item.HeadingColor);
                    item.HeadingFont = string.IsNullOrWhiteSpace(item.HeadingFont) ? null : TextStyles.MatchFont(item.HeadingFont);
                    item.HeadingSize = string.IsNullOrWhiteSpace(item.HeadingSize) ? null : TextStyles.MatchSize(item.HeadingSize);
                }
                if (item.Type != ItemType.Gallery) item.Photos = null;
                if (item.Type != ItemType.Videos) item.Videos = null;
                if (!IsWide(item.Type)) item.Align = null;
                else if (!GalleryAllowed(row.Format, index))
                    return "Galleries and videos can only go in a one-item row, or in the 2/3 part of a two-item row.";

                if (item.Type == ItemType.Videos)
                {
                    item.Videos ??= [];
                    if (item.Videos.Count > MaxVideos) return $"A video grid can have at most {MaxVideos} videos.";
                    foreach (var video in item.Videos)
                    {
                        if (video is null || !IsYouTubeId(video.YouTubeId)) return "A video link isn't a YouTube video. Please add it again.";
                        video.Title = ContentSanitizer.CleanText(video.Title, MaxVideoTitleLength);
                    }
                    item.Align = Alignments.Contains(item.Align) ? item.Align : "center";
                    item.Image = null; item.Width = null; item.Height = null; item.Alt = null; item.Link = null;
                }
                else if (item.Type == ItemType.Gallery)
                {
                    item.Photos ??= [];
                    if (item.Photos.Count > MaxGalleryPhotos) return $"A gallery can have at most {MaxGalleryPhotos} photos.";
                    foreach (var photo in item.Photos)
                    {
                        if (photo is null) return "Invalid gallery photo.";
                        foreach (var file in new[] { photo.Image, photo.Thumb })
                            if (file is null || !Media.MediaService.IsPictureFileName(file) || !mediaExists(file))
                                return "A gallery photo could not be found. Please upload it again.";
                        photo.Width = photo.Width is > 0 and <= 10_000 ? photo.Width : null;
                        photo.Height = photo.Height is > 0 and <= 10_000 ? photo.Height : null;
                        photo.Alt = ContentSanitizer.CleanText(photo.Alt, MaxAltLength);
                    }
                    item.Align = Alignments.Contains(item.Align) ? item.Align : "center";
                    item.Image = null; item.Width = null; item.Height = null; item.Alt = null; item.Link = null;
                }
                else if (item.Type == ItemType.Image)
                {
                    if (item.Image is null || !Media.MediaService.IsPictureFileName(item.Image) || !mediaExists(item.Image))
                        return "A picture could not be found. Please upload it again.";
                    item.Width = item.Width is > 0 and <= 10_000 ? item.Width : null;
                    item.Height = item.Height is > 0 and <= 10_000 ? item.Height : null;
                    item.Alt = ContentSanitizer.CleanText(item.Alt, MaxAltLength);
                    item.Link = string.IsNullOrWhiteSpace(item.Link) ? null : item.Link.Trim();
                    if (item.Link is not null && !ContentSanitizer.IsSafeExternalUrl(item.Link))
                        return "Picture links must be full https:// addresses.";
                }
                else
                {
                    item.Image = null; item.Width = null; item.Height = null; item.Alt = null; item.Link = null;
                }
            }
        }
        return null;
    }

    [GeneratedRegex("^[a-z0-9]{1,16}$")]
    private static partial Regex IdRegex();

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex YouTubeIdRegex();
}
