using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages;

public class GalleryModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.Gallery;
}
