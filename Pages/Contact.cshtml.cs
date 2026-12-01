using BobSite.Services;
using BobSite.Site;

namespace BobSite.Pages;

public class ContactModel(SiteContentService siteContent) : BandPageModel(siteContent)
{
    public override string PageKey => PageKeys.Contact;
}
