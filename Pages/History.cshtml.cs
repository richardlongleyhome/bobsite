using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages;

public class HistoryModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.History;
}
