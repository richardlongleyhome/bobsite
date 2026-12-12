using BobSite.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BobSite.Tenancy;

/// <summary>Looks up bands by host name or slug, with a short in-memory cache.</summary>
public sealed class TenantStore(IServiceScopeFactory scopeFactory, IMemoryCache cache)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    // Bumped on invalidation so every cached entry becomes unreachable at once.
    private int _generation;

    public Task<TenantInfo?> FindByHostAsync(string host, CancellationToken ct = default)
    {
        host = NormaliseHost(host);
        return cache.GetOrCreateAsync($"tenant:{_generation}:host:{host}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Try the exact host first, then without "www." so bands only need to register the bare domain.
            var candidates = host.StartsWith("www.") ? new[] { host, host[4..] } : new[] { host };
            var bandId = await db.BandDomains
                .Where(d => candidates.Contains(d.HostName))
                .OrderBy(d => d.HostName.Length == host.Length ? 0 : 1)
                .Select(d => (int?)d.BandId)
                .FirstOrDefaultAsync(ct);

            return bandId is null ? null : await LoadAsync(db, bandId.Value, ct);
        });
    }

    public Task<TenantInfo?> FindBySlugAsync(string slug, CancellationToken ct = default)
    {
        slug = slug.Trim().ToLowerInvariant();
        return cache.GetOrCreateAsync($"tenant:{_generation}:slug:{slug}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bandId = await db.Bands.Where(b => b.Slug == slug).Select(b => (int?)b.Id).FirstOrDefaultAsync(ct);
            return bandId is null ? null : await LoadAsync(db, bandId.Value, ct);
        });
    }

    /// <summary>Call after changing band settings, languages or domains.</summary>
    public void Invalidate() => Interlocked.Increment(ref _generation);

    public static string NormaliseHost(string host) => host.Trim().TrimEnd('.').ToLowerInvariant();

    private static async Task<TenantInfo?> LoadAsync(AppDbContext db, int bandId, CancellationToken ct)
    {
        var band = await db.Bands
            .IgnoreQueryFilters()
            .Include(b => b.Languages)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bandId && b.IsActive, ct);

        if (band is null) return null;

        var cultures = band.Languages
            .Where(l => l.IsEnabled)
            .OrderBy(l => l.SortOrder).ThenBy(l => l.Culture)
            .Select(l => l.Culture)
            .ToList();

        // The default culture is always available, and listed first.
        cultures.Remove(band.DefaultCulture);
        cultures.Insert(0, band.DefaultCulture);

        // Pages that don't just follow the site's background (most pages do, so this is usually empty).
        var pageBackgrounds = await db.SitePages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.BandId == bandId && p.BackgroundMode != Data.Entities.PageBackgroundMode.Site)
            .ToDictionaryAsync(p => p.PageKey,
                p => new PageBackgroundInfo(p.BackgroundMode, p.BackgroundPicture, p.BackgroundPhonePicture, p.BackgroundVideo), ct);

        return new TenantInfo(band.Id, band.Name, band.Slug, band.DefaultCulture, cultures,
            band.BackgroundLandscape, band.BackgroundPortrait, band.BackgroundDarkness, band.BackgroundFocus, band.DefaultFont, band.Logo,
            band.BackgroundVideo, band.BackgroundDefault, pageBackgrounds,
            band.MenuStyle, band.MenuTextColour, band.MenuEdgeColour);
    }
}
