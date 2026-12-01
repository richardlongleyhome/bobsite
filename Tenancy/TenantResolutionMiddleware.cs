namespace BobSite.Tenancy;

/// <summary>
/// Resolves the band from the request's host name (e.g. rumkicks.com) so each band
/// appears to visitors as an entirely separate site.
///
/// Development only: add ?band={slug} to any URL to switch band on localhost.
/// The choice is remembered in a cookie.
/// </summary>
public sealed class TenantResolutionMiddleware(RequestDelegate next, IWebHostEnvironment env)
{
    private const string DevBandCookie = "bobsite-dev-band";

    public async Task InvokeAsync(HttpContext context, TenantStore store, ITenantContext tenantContext)
    {
        TenantInfo? tenant = null;

        if (env.IsDevelopment())
            tenant = await ResolveDevOverrideAsync(context, store);

        tenant ??= await store.FindByHostAsync(context.Request.Host.Host, context.RequestAborted);

        if (tenant is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "text/plain";
            await context.Response.WriteAsync("Site not found.");
            return;
        }

        tenantContext.Set(tenant);
        await next(context);
    }

    private static async Task<TenantInfo?> ResolveDevOverrideAsync(HttpContext context, TenantStore store)
    {
        var fromQuery = context.Request.Query["band"].ToString();
        if (!string.IsNullOrWhiteSpace(fromQuery))
        {
            var tenant = await store.FindBySlugAsync(fromQuery);
            if (tenant is not null)
                context.Response.Cookies.Append(DevBandCookie, tenant.Slug, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true });
            return tenant;
        }

        var fromCookie = context.Request.Cookies[DevBandCookie];
        return string.IsNullOrWhiteSpace(fromCookie) ? null : await store.FindBySlugAsync(fromCookie);
    }
}
