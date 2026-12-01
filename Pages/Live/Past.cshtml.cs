using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages.Live;

public class PastModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.LivePast;
}
