using BobSite.Data.Entities;

namespace BobSite.Site;

public static class PageKeys
{
    public const string Home = "Home";
    public const string News = "News";
    public const string Live = "Live";
    public const string LiveUpcoming = "LiveUpcoming";
    public const string LivePast = "LivePast";
    public const string Music = "Music";
    public const string History = "History";
    public const string Gallery = "Gallery";
    public const string Shop = "Shop";
    public const string ShopMusic = "ShopMusic";
    public const string ShopMerch = "ShopMerch";
    public const string Contact = "Contact";
    public const string Subscribe = "Subscribe";
    public const string Game = "Game";
}

/// <param name="Key">Stable identifier stored in the database.</param>
/// <param name="ParentKey">Menu group this page sits under, if any.</param>
/// <param name="RazorPage">Razor page path used for link generation.</param>
/// <param name="DefaultTitle">Initial (English) title for newly provisioned bands.</param>
/// <param name="IsGroup">A menu heading whose page just redirects to its first enabled child.</param>
/// <param name="CanDisable">Whether admins can switch the page off. Pages that can't are always treated as on.</param>
/// <param name="HasEntries">The page owns a list of entries, edited with the page editor.</param>
/// <param name="DefaultSort">How entries are ordered until the band chooses otherwise.</param>
/// <param name="EntriesFrom">Shows another page's entries instead of its own (Live › Upcoming/Past).</param>
/// <param name="ShowsExpired">Shows only expired entries (Past shows), rather than only current ones.</param>
/// <param name="FixedSort">The order can't be changed in the admin (gigs: each view below has its own fixed order).</param>
/// <param name="ChildrenAsToggle">In the menu the group is one link; its sub-pages are a toggle at the top of the page.</param>
/// <param name="Subscribable">Offered on the Subscribe page, for pages with entries (not Home, Contact or Subscribe itself).</param>
/// <param name="SingleEntry">The page has exactly one permanent entry (Music: its videos). The admin edits it directly; there is no adding, sorting or deleting entries.</param>
/// <param name="ChildrenAsTiles">In the menu the page is one link; its sub-pages are tiles on the page (Shop: Music and Merch).</param>
/// <param name="OnlyForBand">The slug of the one band that has this page (Game: Rumkicks). Other bands never get it: no page row, no menu link, no admin row.</param>
/// <param name="Translatable">The title is edited and translated in the admin. When false it stays the default title in every language.</param>
/// <param name="AdminPage">An admin page of its own (area-relative), used in place of the standard page editor.</param>
/// <param name="NoBackground">The page shows no background picture or video, just the plain dark colour (Game: the stage doesn't fill the screen, so a picture would show round it).</param>
public sealed record PageDefinition(
    string Key,
    string? ParentKey,
    string RazorPage,
    string DefaultTitle,
    int DefaultOrder,
    bool IsGroup = false,
    bool CanDisable = true,
    bool HasEntries = false,
    EntrySortMode DefaultSort = EntrySortMode.Manual,
    string? EntriesFrom = null,
    bool ShowsExpired = false,
    bool FixedSort = false,
    bool ChildrenAsToggle = false,
    bool Subscribable = true,
    bool SingleEntry = false,
    bool ChildrenAsTiles = false,
    string? OnlyForBand = null,
    bool Translatable = true,
    string? AdminPage = null,
    bool NoBackground = false)
{
    /// <summary>Whether the band with this slug has the page.</summary>
    public bool IsFor(string bandSlug) => OnlyForBand is null || string.Equals(OnlyForBand, bandSlug, StringComparison.OrdinalIgnoreCase);

    /// <summary>The page whose entries this page displays, or null if it shows none.</summary>
    public string? EntryListKey => HasEntries ? Key : EntriesFrom;

    /// <summary>
    /// The sub-pages are shown on this page (a toggle or tiles) rather than as pages of their own: one menu link,
    /// no row or edit page for the sub-pages in the admin, and their titles edited here as labels.
    /// </summary>
    public bool ChildrenOnPage => ChildrenAsToggle || ChildrenAsTiles;
}

/// <summary>
/// The fixed set of pages every band site has. Bands can switch pages on/off and edit
/// their content, but the structure is defined here. To add a page in a later phase,
/// add it here and create the Razor page; it is provisioned for every band at startup.
/// </summary>
public static class SiteMap
{
    public static readonly IReadOnlyList<PageDefinition> All =
    [
        new(PageKeys.Home,         null,          "/Index",         "Home",         0, CanDisable: false, HasEntries: true, Subscribable: false),
        new(PageKeys.News,         null,          "/News",          "News",         5, HasEntries: true, DefaultSort: EntrySortMode.PostedNewestFirst),
        // Gigs are edited once, on the Live Shows group. Each gig's expiry date (the gig date, or the end of a tour)
        // puts it under Upcoming (soonest first) or, once it has passed, under Past (most recent first).
        new(PageKeys.Live,         null,          "/Live/Index",    "Live Shows",   10, IsGroup: true, HasEntries: true, DefaultSort: EntrySortMode.ExpiryEarliestFirst, FixedSort: true, ChildrenAsToggle: true),
        new(PageKeys.LiveUpcoming, PageKeys.Live, "/Live/Upcoming", "Upcoming",     11, EntriesFrom: PageKeys.Live, CanDisable: false, DefaultSort: EntrySortMode.ExpiryEarliestFirst),
        new(PageKeys.LivePast,     PageKeys.Live, "/Live/Past",     "Past",         12, EntriesFrom: PageKeys.Live, CanDisable: false, DefaultSort: EntrySortMode.ExpiryLatestFirst, ShowsExpired: true),
        new(PageKeys.Music,        null,          "/Music",         "Music",        20, HasEntries: true, SingleEntry: true),
        new(PageKeys.History,      null,          "/History",       "History",      30, HasEntries: true),
        new(PageKeys.Gallery,      null,          "/Gallery",       "Gallery",      40, HasEntries: true),
        // One Shop page: a tile per shop category (Music, Merch) holding its links, all managed on the Shop page in the admin.
        // The sub-pages exist only for their titles, which are the tiles' headings (see ShopTiles).
        new(PageKeys.Shop,         null,          "/Shop/Index",    "Shop",         50, ChildrenAsTiles: true),
        new(PageKeys.ShopMusic,    PageKeys.Shop, "/Shop/Index",    "Music",        51, CanDisable: false, Subscribable: false),
        new(PageKeys.ShopMerch,    PageKeys.Shop, "/Shop/Index",    "Merch",        52, CanDisable: false, Subscribable: false),
        new(PageKeys.Contact,      null,          "/Contact",       "Contact",      70, HasEntries: true, Subscribable: false),
        // The mailing list sign-up. Its entries are an introduction above the form.
        new(PageKeys.Subscribe,    null,          "/Subscribe",     "Subscribe",    80, HasEntries: true, Subscribable: false),
        // Rumkicks only: the "Don't Touch My Head" browser game (wwwroot/games/yeawon) with its top-5 leaderboard.
        // No content or translations; the admin switches it on/off and removes leaderboard names (Admin/Game).
        new(PageKeys.Game,         null,          "/Game",          "Game",         90, Subscribable: false, Translatable: false,
            AdminPage: "/Game/Index", OnlyForBand: "rumkicks", NoBackground: true),
    ];

    /// <summary>The Shop page's tiles, in order: the sub-page whose title is the heading, and the category of links it holds.</summary>
    public static readonly IReadOnlyList<(string PageKey, ShopCategory Category)> ShopTiles =
        [(PageKeys.ShopMusic, ShopCategory.Music), (PageKeys.ShopMerch, ShopCategory.Merch)];

    private static readonly Dictionary<string, PageDefinition> ByKey = All.ToDictionary(p => p.Key);

    public static PageDefinition Get(string key) => ByKey[key];

    public static bool TryGet(string key, out PageDefinition definition) => ByKey.TryGetValue(key, out definition!);

    public static IEnumerable<PageDefinition> ChildrenOf(string key) => All.Where(p => p.ParentKey == key);

    /// <summary>The page with this key, if the band with this slug has it (not another band's own page).</summary>
    public static bool TryGetForBand(string key, string bandSlug, out PageDefinition definition) =>
        TryGet(key, out definition) && definition.IsFor(bandSlug);

    /// <summary>Pages that display the given page's entries (e.g. Upcoming and Past for Live).</summary>
    public static IEnumerable<PageDefinition> ShowingEntriesOf(string key) => All.Where(p => p.EntriesFrom == key);
}
