using BobSite.Data;
using BobSite.Services;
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
            await SeedDevelopmentAsync(app, db, provisioning, services.GetRequiredService<InviteService>(), logger);

        await provisioning.EnsurePagesForAllBandsAsync();
    }

    private static async Task SeedDevelopmentAsync(WebApplication app, AppDbContext db, BandProvisioning provisioning, InviteService invites, ILogger logger)
    {
        if (!await db.Bands.AnyAsync())
            await provisioning.CreateBandAsync("Demo Band", "demo", ["localhost"], ["en", "de", "fr"]);

        // Until the demo band has an admin, print a fresh registration link on every start.
        var demo = await db.Bands.FirstOrDefaultAsync(b => b.Slug == "demo");
        if (demo is null || await db.Users.AnyAsync(u => u.BandId == demo.Id)) return;

        var stale = await db.RegistrationInvites.IgnoreQueryFilters().Where(i => i.BandId == demo.Id && i.UsedUtc == null).ToListAsync();
        db.RegistrationInvites.RemoveRange(stale);
        await db.SaveChangesAsync();

        var (_, code) = await invites.CreateAsync(demo.Id, null, TimeSpan.FromDays(1), null);
        var adminPath = app.Configuration.GetValue("Admin:Path", "admin");
        logger.LogWarning("No admin user yet for the demo band. Register at: /{AdminPath}/account/register?code={Code}", adminPath, code);
    }
}
