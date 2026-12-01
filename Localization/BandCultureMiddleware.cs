using System.Globalization;
using BobSite.Tenancy;
using Microsoft.Net.Http.Headers;

namespace BobSite.Localization;

/// <summary>
/// Chooses the display language from the band's enabled languages:
/// the visitor's saved choice (cookie), then their browser preference, then the band default.
/// </summary>
public sealed class BandCultureMiddleware(RequestDelegate next)
{
    public const string CookieName = "bobsite-lang";

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        var tenant = tenantContext.Current;
        var culture = Pick(context, tenant);

        var info = CultureInfo.GetCultureInfo(culture);
        CultureInfo.CurrentCulture = info;
        CultureInfo.CurrentUICulture = info;

        await next(context);
    }

    private static string Pick(HttpContext context, TenantInfo tenant)
    {
        var fromCookie = context.Request.Cookies[CookieName];
        if (fromCookie is not null && tenant.Cultures.Contains(fromCookie))
            return fromCookie;

        var accepted = context.Request.GetTypedHeaders().AcceptLanguage
            .OrderByDescending(h => h.Quality ?? 1);
        foreach (var header in accepted)
        {
            var requested = header.Value.ToString();
            var match = tenant.Cultures.FirstOrDefault(c => string.Equals(c, requested, StringComparison.OrdinalIgnoreCase))
                        ?? tenant.Cultures.FirstOrDefault(c => string.Equals(c, requested.Split('-')[0], StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match;
        }

        return tenant.DefaultCulture;
    }

    public static string DisplayName(string culture)
    {
        var native = CultureInfo.GetCultureInfo(culture).NativeName;
        return native.Length > 0 ? char.ToUpper(native[0], CultureInfo.GetCultureInfo(culture)) + native[1..] : culture;
    }
}
