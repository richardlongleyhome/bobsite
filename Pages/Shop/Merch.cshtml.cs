using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages.Shop;

public class MerchModel(SiteContentService siteContent) : ShopPageModel(siteContent)
{
    public override string PageKey => PageKeys.ShopMerch;
    protected override ShopCategory Category => ShopCategory.Merch;
}
