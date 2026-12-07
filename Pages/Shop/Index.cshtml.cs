using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages.Shop;

/// <summary>
/// The Shop page: its intro entries, then a tile per shop category (Music, Merch) listing that category's links,
/// which open in a new tab. A tile's heading is the title of its sub-page (ShopMusic, ShopMerch), edited on the Shop page in the admin.
/// A tile with no links is left out.
/// </summary>
public class IndexModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.Shop;

    public record Tile(string Heading, IReadOnlyList<ShopLinkView> Links);

    public List<Tile> Tiles { get; } = [];

    private static readonly (string PageKey, ShopCategory Category)[] TileSources =
        [(PageKeys.ShopMusic, ShopCategory.Music), (PageKeys.ShopMerch, ShopCategory.Merch)];

    protected override async Task LoadAsync()
    {
        foreach (var (pageKey, category) in TileSources)
        {
            var links = await SiteContent.GetShopLinksAsync(category);
            if (links.Count > 0) Tiles.Add(new Tile(await SiteContent.GetTitleAsync(pageKey), links));
        }
    }
}
