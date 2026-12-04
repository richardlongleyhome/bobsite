using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Infrastructure;

public static class StartupTasks
{
    /// <summary>Applies migrations, provisions pages, and in Development seeds a demo band.</summary>
    public static async Task RunAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AppDbContext>();
        var logger = services.GetRequiredService<ILogger<WebApplication>>();

        if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
            await db.Database.MigrateAsync();

        var provisioning = services.GetRequiredService<BandProvisioning>();

        if (app.Environment.IsDevelopment())
            await SeedDevelopmentAsync(app, db, provisioning, services, logger);

        await provisioning.EnsurePagesForAllBandsAsync();
    }

    private static async Task SeedDevelopmentAsync(WebApplication app, AppDbContext db, BandProvisioning provisioning, IServiceProvider services, ILogger logger)
    {
        var options = app.Configuration.GetSection(DevSiteOptions.Section).Get<DevSiteOptions>() ?? new DevSiteOptions();
        await DevSite.EnsureAsync(options, db, provisioning, services.GetRequiredService<UserManager<ApplicationUser>>(), logger);
        if (options.AutoLogin)
        {
            logger.LogWarning("Development auto-login is ON: every visitor to {Band} on localhost is signed in as {Email}.", options.BandName, options.AdminEmail);
            return;
        }

        // Until the development band has an admin, print a fresh registration link on every start.
        var band = await db.Bands.FirstOrDefaultAsync(b => b.Slug == options.BandSlug);
        if (band is null || await db.Users.AnyAsync(u => u.BandId == band.Id)) return;

        var stale = await db.RegistrationInvites.IgnoreQueryFilters().Where(i => i.BandId == band.Id && i.UsedUtc == null).ToListAsync();
        db.RegistrationInvites.RemoveRange(stale);
        await db.SaveChangesAsync();

        var invites = services.GetRequiredService<InviteService>();
        var (_, code) = await invites.CreateAsync(band.Id, null, TimeSpan.FromDays(1), null);
        var adminPath = app.Configuration.GetValue("Admin:Path", "admin");
        logger.LogWarning("No admin user yet for the development band. Register at: /{AdminPath}/account/register?code={Code}", adminPath, code);
    }
}
