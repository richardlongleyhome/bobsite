using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages;

public class IndexModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.Home;
}
