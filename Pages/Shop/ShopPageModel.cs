using BobSite.Data.Entities;
using BobSite.Services;

namespace BobSite.Pages.Shop;

/// <summary>Shop pages list external links (Bandcamp etc.) that open in a new tab.</summary>
public abstract class ShopPageModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    protected abstract ShopCategory Category { get; }

    public IReadOnlyList<ShopLinkView> Links { get; private set; } = [];

    protected override async Task LoadAsync() => Links = await SiteContent.GetShopLinksAsync(Category);
}
