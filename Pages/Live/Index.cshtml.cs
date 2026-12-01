using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages.Live;

public class IndexModel(SiteContentService siteContent) : GroupPageModel(siteContent)
{
    public override string GroupKey => PageKeys.Live;
}
