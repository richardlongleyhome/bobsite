using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages;

public class NewsModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.News;
}
