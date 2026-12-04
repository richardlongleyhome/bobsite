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

public enum ItemType { Empty, Text, Image }

/// <summary>Structure of an entry: its rows and their items. Text is stored separately per language.</summary>
public sealed class EntryLayout
{
    public List<EntryRow> Rows { get; set; } = [];

    /// <summary>A new entry: one row holding a single item.</summary>
    public static EntryLayout CreateDefault() => new()
    {
        Rows = [new EntryRow { Id = "r1", Format = RowFormat.One, Items = [new EntryItem { Id = "i1", Type = ItemType.Empty }] }],
    };

    [JsonIgnore]
    public IEnumerable<EntryItem> Items => Rows.SelectMany(r => r.Items);

    [JsonIgnore]
    public IEnumerable<string> TextItemIds => Items.Where(i => i.Type == ItemType.Text).Select(i => i.Id);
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
}

public static partial class EntryJson
{
    public const int MaxRows = 50;
    public const int MaxAltLength = 300;
    public const int MaxTextItemLength = 50_000;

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

    /// <summary>Reads stored layout JSON. Stored JSON was validated on save, so a failure here means corruption: fall back to empty.</summary>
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

            foreach (var item in row.Items)
            {
                if (!IdRegex().IsMatch(item.Id ?? "") || !ids.Add(item.Id!)) return "Invalid item id.";
                if (!Enum.IsDefined(item.Type)) return "Invalid item type.";

                if (item.Type == ItemType.Image)
                {
                    if (item.Image is null || !Media.MediaService.IsValidFileName(item.Image) || !mediaExists(item.Image))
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
}
