using System.Text;
using BobSite.Localization;
using BobSite.Services.Media;
using BobSite.Tenancy;

namespace BobSite.Infrastructure;

public static class SiteEndpoints
{
    public static void MapSiteEndpoints(this IEndpointRouteBuilder app)
    {
        // Language switcher: /lang/de?returnUrl=/music
        app.MapGet("/lang/{culture}", (string culture, string? returnUrl, HttpContext context, ITenantContext tenant) =>
        {
            if (tenant.Current.Cultures.Contains(culture))
            {
                context.Response.Cookies.Append(BandCultureMiddleware.CookieName, culture, new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = context.Request.IsHttps,
                    IsEssential = true,
                });
            }

            // Only ever redirect within this site.
            var target = !string.IsNullOrEmpty(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//") && !returnUrl.StartsWith("/\\")
                ? returnUrl
                : "/";
            return Results.LocalRedirect(target);
        });

        // Uploaded pictures. Each band only ever sees its own folder.
        app.MapGet("/media/{fileName}", (string fileName, MediaService media, HttpContext context) =>
        {
            if (media.Resolve(fileName) is not { } file) return Results.NotFound();
            // File names are random and never reused, so the file can be cached for good.
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            return Results.File(file.Path, file.ContentType, enableRangeProcessing: true);
        });

        // Per-band CSS variables for the background images (keeps the CSP free of inline styles).
        app.MapGet("/band.css", (ITenantContext tenant) =>
        {
            var t = tenant.Current;
            var css = new StringBuilder(":root{");
            if (BackgroundImage.IsValid(t.BackgroundLandscape))
                css.Append($"--bg-landscape:url(\"{t.BackgroundLandscape}\");");
            if (BackgroundImage.IsValid(t.BackgroundPortrait))
                css.Append($"--bg-portrait:url(\"{t.BackgroundPortrait}\");");
            css.Append('}');
            return Results.Text(css.ToString(), "text/css; charset=utf-8");
        });
    }
}

public static class BackgroundImage
{
    /// <summary>Site-relative path (/bands/x/bg.jpg) or https URL, with no characters that could break out of CSS url("...").</summary>
    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 500) return false;
        if (value.Any(c => c is '"' or '\'' or '(' or ')' or '\\' or '<' or '>' or ';' or '{' or '}' || char.IsWhiteSpace(c) || char.IsControl(c)))
            return false;
        if (value.StartsWith('/') && !value.StartsWith("//")) return true;
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
    }
}
