using System.Security.Claims;
using BobSite.Data.Entities;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace BobSite.Infrastructure;

public static class BandClaims
{
    public const string BandId = "bobsite:band_id";
}

/// <summary>Adds the user's band to their sign-in cookie.</summary>
public sealed class BandUserClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser>(userManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(BandClaims.BandId, user.BandId.ToString()));
        return identity;
    }
}

/// <summary>Signed-in user must belong to the band whose site is being served.</summary>
public sealed class SameBandRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "BandAdmin";
}

public sealed class SameBandHandler(ITenantContext tenant) : AuthorizationHandler<SameBandRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, SameBandRequirement requirement)
    {
        var claim = context.User.FindFirst(BandClaims.BandId)?.Value;
        if (tenant.HasTenant && claim == tenant.Current.BandId.ToString())
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Conservative security headers. The CSP is relaxed only where a feature needs it, each with its reason below
/// (pictures resized in the browser, the editor's text styles, YouTube videos). Keep it that way when adding features.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IConfiguration config)
{
    private readonly string _adminPrefix = "/" + config.GetValue("Admin:Path", "admin")!.Trim('/');

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            // blob: lets the admin open a chosen picture in the browser to resize it before upload
            // (page editor, background). Only this site's own scripts can create blob: addresses.
            "img-src 'self' https: data: blob:; " +
            "style-src 'self'; " +
            // Inline style *attributes* carry the page editor's text colour/font/size. The sanitiser only
            // keeps those exact properties and values, and <style> elements stay blocked (style-src-elem).
            "style-src-elem 'self'; " +
            "style-src-attr 'unsafe-inline'; " +
            "script-src 'self'; " +
            "font-src 'self'; " +
            // YouTube videos (page editor's video grids) play in the privacy-enhanced player, loaded only when clicked.
            "frame-src https://www.youtube-nocookie.com; " +
            "connect-src 'self'; " +
            "frame-ancestors 'none'; " +
            "base-uri 'self'; " +
            "form-action 'self'; " +
            "object-src 'none'";

        if (context.Request.Path.StartsWithSegments(_adminPrefix, StringComparison.OrdinalIgnoreCase))
        {
            headers["X-Robots-Tag"] = "noindex, nofollow";
            headers["Cache-Control"] = "no-store";
        }

        return next(context);
    }
}

/// <summary>Names of the rate-limiting policies set up in Program.cs.</summary>
public static class RateLimits
{
    /// <summary>Login, registration: slows down password and invite-code guessing.</summary>
    public const string Auth = "auth";

    /// <summary>Public forms such as Subscribe: limits form posts per visitor; viewing the page isn't limited.</summary>
    public const string PublicForms = "public-forms";

    /// <summary>The Game page's leaderboard: limits score posts per visitor.</summary>
    public const string GameScores = "game-scores";
}
