using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages;

public class MusicModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.Music;
}
