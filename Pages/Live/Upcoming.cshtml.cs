using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages.Live;

public class UpcomingModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.LiveUpcoming;
}
