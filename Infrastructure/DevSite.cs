using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Infrastructure;

/// <summary>
/// Development-only setup ("DevSite" in appsettings.Development.json): one band on localhost, and an
/// admin who is signed in automatically on every request, so account security can be left for later.
/// Never active outside the Development environment.
/// </summary>
public sealed class DevSiteOptions
{
    public const string Section = "DevSite";

    public string BandName { get; set; } = "Rumkicks";
    public string BandSlug { get; set; } = "rumkicks";
    public string[] Languages { get; set; } = ["en", "de", "fr"];

    /// <summary>Sign every request in as <see cref="AdminEmail"/> (created if missing, with no password).</summary>
    public bool AutoLogin { get; set; }
    public string AdminEmail { get; set; } = "admin@rumkicks.local";
    public string? AdminName { get; set; }
}

public static class DevSite
{
    /// <summary>Makes sure the development band exists on localhost, and the auto-login admin if enabled.</summary>
    public static async Task EnsureAsync(DevSiteOptions options, AppDbContext db, BandProvisioning provisioning,
        UserManager<ApplicationUser> users, ILogger logger)
    {
        var band = await db.Bands.FirstOrDefaultAsync(b => b.Slug == options.BandSlug);

        if (band is null)
        {
            // Earlier development databases had a "Demo Band" on localhost: keep its content and rename it.
            var demo = await db.Bands.FirstOrDefaultAsync(b => b.Slug == "demo");
            if (demo is not null)
            {
                var oldName = demo.Name;
                demo.Name = options.BandName;
                demo.Slug = options.BandSlug;
                var homeTitle = await db.PageContents.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.BandId == demo.Id && c.PageKey == Site.PageKeys.Home && c.Culture == demo.DefaultCulture);
                if (homeTitle is not null && homeTitle.Title == oldName) homeTitle.Title = options.BandName;
                await db.SaveChangesAsync();
                band = demo;
                logger.LogInformation("Renamed development band '{Old}' to '{New}'.", oldName, options.BandName);
            }
            else
            {
                band = await provisioning.CreateBandAsync(options.BandName, options.BandSlug, ["localhost"], options.Languages);
            }
        }

        if (!options.AutoLogin) return;

        var user = await users.FindByEmailAsync(options.AdminEmail);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = options.AdminEmail,
                Email = options.AdminEmail,
                EmailConfirmed = true,
                BandId = band.Id,
                DisplayName = options.AdminName,
            };
            // No password: this account can only be used through development auto-login.
            var result = await users.CreateAsync(user);
            if (!result.Succeeded)
                throw new InvalidOperationException("Could not create the development admin: " + string.Join("; ", result.Errors.Select(e => e.Description)));
            logger.LogInformation("Created development admin {Email} for {Band}.", options.AdminEmail, band.Name);
        }
        else if (user.BandId != band.Id)
        {
            logger.LogWarning("Development admin {Email} belongs to another band; auto-login will not work for {Band}.", options.AdminEmail, band.Name);
        }
    }
}

/// <summary>Signs the development admin in when nobody is signed in on the development band's site.</summary>
public sealed class DevAutoLoginMiddleware
{
    private readonly RequestDelegate _next;
    private readonly DevSiteOptions _options;

    public DevAutoLoginMiddleware(RequestDelegate next, IConfiguration config, IWebHostEnvironment env)
    {
        // Belt and braces: Program.cs only adds this in Development, but refuse to run anywhere else.
        if (!env.IsDevelopment()) throw new InvalidOperationException("Auto-login is only allowed in Development.");
        _next = next;
        _options = config.GetSection(DevSiteOptions.Section).Get<DevSiteOptions>() ?? new DevSiteOptions();
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenant,
        UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn)
    {
        if (context.User.Identity?.IsAuthenticated != true && tenant.HasTenant && tenant.Current.Slug == _options.BandSlug)
        {
            var user = await users.FindByEmailAsync(_options.AdminEmail);
            if (user is not null && user.BandId == tenant.Current.BandId)
            {
                await signIn.SignInAsync(user, isPersistent: true);
                context.User = await signIn.CreateUserPrincipalAsync(user); // signed in for this request too
            }
        }

        await _next(context);
    }
}
