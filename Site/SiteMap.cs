namespace BobSite.Site;

public static class PageKeys
{
    public const string Home = "Home";
    public const string Live = "Live";
    public const string LiveUpcoming = "LiveUpcoming";
    public const string LivePast = "LivePast";
    public const string Music = "Music";
    public const string History = "History";
    public const string Gallery = "Gallery";
    public const string Shop = "Shop";
    public const string ShopMusic = "ShopMusic";
    public const string ShopMerch = "ShopMerch";
    public const string Social = "Social";
    public const string Contact = "Contact";
}

/// <param name="Key">Stable identifier stored in the database.</param>
/// <param name="ParentKey">Menu group this page sits under, if any.</param>
/// <param name="RazorPage">Razor page path used for link generation.</param>
/// <param name="DefaultTitle">Initial (English) title for newly provisioned bands.</param>
/// <param name="IsGroup">A menu heading whose page just redirects to its first enabled child.</param>
/// <param name="CanDisable">Whether admins can switch the page off.</param>
public sealed record PageDefinition(
    string Key,
    string? ParentKey,
    string RazorPage,
    string DefaultTitle,
    int DefaultOrder,
    bool IsGroup = false,
    bool CanDisable = true);

/// <summary>
/// The fixed set of pages every band site has. Bands can switch pages on/off and edit
/// their content, but the structure is defined here. To add a page in a later phase,
/// add it here and create the Razor page; it is provisioned for every band at startup.
/// </summary>
public static class SiteMap
{
    public static readonly IReadOnlyList<PageDefinition> All =
    [
        new(PageKeys.Home,         null,             "/Index",         "Home",       0, CanDisable: false),
        new(PageKeys.Live,         null,             "/Live/Index",    "Live Shows", 10, IsGroup: true),
        new(PageKeys.LiveUpcoming, PageKeys.Live,    "/Live/Upcoming", "Upcoming",   11),
        new(PageKeys.LivePast,     PageKeys.Live,    "/Live/Past",     "Past",       12),
        new(PageKeys.Music,        null,             "/Music",         "Music",      20),
        new(PageKeys.History,      null,             "/History",       "History",    30),
        new(PageKeys.Gallery,      null,             "/Gallery",       "Gallery",    40),
        new(PageKeys.Shop,         null,             "/Shop/Index",    "Shop",       50, IsGroup: true),
        new(PageKeys.ShopMusic,    PageKeys.Shop,    "/Shop/Music",    "Music",      51),
        new(PageKeys.ShopMerch,    PageKeys.Shop,    "/Shop/Merch",    "Merch",      52),
        new(PageKeys.Social,       null,             "/Social",        "Social Media", 60),
        new(PageKeys.Contact,      null,             "/Contact",       "Contact",    70),
    ];

    private static readonly Dictionary<string, PageDefinition> ByKey = All.ToDictionary(p => p.Key);

    public static PageDefinition Get(string key) => ByKey[key];

    public static bool TryGet(string key, out PageDefinition definition) => ByKey.TryGetValue(key, out definition!);

    public static IEnumerable<PageDefinition> ChildrenOf(string key) => All.Where(p => p.ParentKey == key);
}
