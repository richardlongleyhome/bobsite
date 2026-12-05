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

        // Per-band CSS variables for the background images and their dark layer (keeps the CSP free of inline styles).
        app.MapGet("/band.css", (ITenantContext tenant) =>
        {
            var t = tenant.Current;
            var css = new StringBuilder(":root{");
            if (BackgroundImage.IsValid(t.BackgroundLandscape))
                css.Append($"--bg-landscape:url(\"{t.BackgroundLandscape}\");");
            if (BackgroundImage.IsValid(t.BackgroundPortrait))
                css.Append($"--bg-portrait:url(\"{t.BackgroundPortrait}\");");
            css.Append($"--site-overlay:{BackgroundImage.Overlay(t.BackgroundDarkness)};");
            css.Append($"--bg-position:center {Math.Clamp(t.BackgroundFocus, 0, 100)}%;");
            css.Append('}');
            return Results.Text(css.ToString(), "text/css; charset=utf-8");
        });
    }
}

public static class BackgroundImage
{
    /// <summary>
    /// Darkness of the black layer over the background, in percent. The minimum keeps white text readable
    /// on the brightest photo; above the maximum the picture would barely show.
    /// </summary>
    public const int MinDarkness = 50, MaxDarkness = 90, DefaultDarkness = 70;

    /// <summary>The choices for which part of the picture stays in view (percent from the top), with their labels.</summary>
    public static readonly IReadOnlyList<(int Value, string Label)> FocusOptions = [(0, "Top"), (50, "Middle"), (100, "Bottom")];
    public const int DefaultFocus = 50;

    /// <summary>CSS for the black layer: the chosen darkness at the top, a little darker towards the bottom.</summary>
    public static string Overlay(int darkness)
    {
        var top = Math.Clamp(darkness, MinDarkness, MaxDarkness) / 100.0;
        var bottom = Math.Min(top + 0.1, 0.95);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"linear-gradient(rgba(0,0,0,{top:0.##}),rgba(0,0,0,{bottom:0.##}))");
    }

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
