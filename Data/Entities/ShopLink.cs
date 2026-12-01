using System.ComponentModel.DataAnnotations;

namespace BobSite.Data.Entities;

public enum ShopCategory
{
    Music = 0,
    Merch = 1,
}

/// <summary>An external shop link (e.g. a Bandcamp page). Opens in a new tab.</summary>
public class ShopLink : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    public ShopCategory Category { get; set; }

    [MaxLength(1000)]
    public required string Url { get; set; }

    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }

    public List<ShopLinkTranslation> Translations { get; set; } = [];
}

public class ShopLinkTranslation : IBandScoped
{
    public int Id { get; set; }
    public int BandId { get; set; }

    public int ShopLinkId { get; set; }
    public ShopLink? ShopLink { get; set; }

    [MaxLength(20)]
    public required string Culture { get; set; }

    [MaxLength(200)]
    public string Label { get; set; } = "";

    [MaxLength(1000)]
    public string Description { get; set; } = "";

    public bool IsMachineTranslated { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}
