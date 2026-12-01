using BobSite.Data.Entities;
using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages.Shop;

public class MusicModel(SiteContentService siteContent) : ShopPageModel(siteContent)
{
    public override string PageKey => PageKeys.ShopMusic;
    protected override ShopCategory Category => ShopCategory.Music;
}
