using System.Globalization;
using System.Text.RegularExpressions;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Infrastructure;

/// <summary>Creates bands and keeps each band's page rows in step with <see cref="SiteMap"/>.</summary>
public sealed partial class BandProvisioning(AppDbContext db, ILogger<BandProvisioning> logger)
{
    public async Task<Band> CreateBandAsync(string name, string slug, IEnumerable<string> domains, IEnumerable<string> cultures)
    {
        slug = slug.Trim().ToLowerInvariant();
        if (!SlugRegex().IsMatch(slug))
            throw new ArgumentException("Slug must be lowercase letters, digits and hyphens.", nameof(slug));
        if (await db.Bands.AnyAsync(b => b.Slug == slug))
            throw new InvalidOperationException($"A band with slug '{slug}' already exists.");

        var cultureList = cultures.Select(NormaliseCulture).Distinct().ToList();
        if (cultureList.Count == 0) cultureList.Add("en");

        var hostList = domains.Select(TenantStore.NormaliseHost).Where(h => h.Length > 0).Distinct().ToList();
        var taken = await db.BandDomains.Where(d => hostList.Contains(d.HostName)).Select(d => d.HostName).ToListAsync();
        if (taken.Count > 0)
            throw new InvalidOperationException($"Domain(s) already in use: {string.Join(", ", taken)}");

        var band = new Band
        {
            Name = name.Trim(),
            Slug = slug,
            DefaultCulture = cultureList[0],
            Domains = hostList.Select(h => new BandDomain { HostName = h }).ToList(),
            Languages = cultureList.Select((c, i) => new BandLanguage { Culture = c, SortOrder = i }).ToList(),
        };
        db.Bands.Add(band);
        await db.SaveChangesAsync();

        await EnsurePagesAsync(band);
        logger.LogInformation("Created band {Name} ({Slug}) on {Domains}", band.Name, band.Slug, string.Join(", ", hostList));
        return band;
    }

    /// <summary>Adds any missing page rows (and default-language titles) for every band.</summary>
    public async Task EnsurePagesForAllBandsAsync()
    {
        foreach (var band in await db.Bands.AsNoTracking().ToListAsync())
            await EnsurePagesAsync(band);
    }

    private async Task EnsurePagesAsync(Band band)
    {
        var existingPages = await db.SitePages.IgnoreQueryFilters()
            .Where(p => p.BandId == band.Id).Select(p => p.PageKey).ToListAsync();
        var existingContent = await db.PageContents.IgnoreQueryFilters()
            .Where(c => c.BandId == band.Id && c.Culture == band.DefaultCulture).Select(c => c.PageKey).ToListAsync();

        // Pages that belong to one band only (Game: Rumkicks) are never created for the others.
        foreach (var def in SiteMap.All.Where(d => d.IsFor(band.Slug)))
        {
            if (!existingPages.Contains(def.Key))
                db.SitePages.Add(new SitePage { BandId = band.Id, PageKey = def.Key, IsEnabled = true, SortOrder = def.DefaultOrder });

            if (!existingContent.Contains(def.Key))
                db.PageContents.Add(new PageContent
                {
                    BandId = band.Id,
                    PageKey = def.Key,
                    Culture = band.DefaultCulture,
                    Title = def.Key == PageKeys.Home ? band.Name : def.DefaultTitle,
                });
        }

        await db.SaveChangesAsync();
    }

    public static string NormaliseCulture(string culture)
    {
        // Throws CultureNotFoundException for nonsense codes.
        var info = CultureInfo.GetCultureInfo(culture.Trim());
        if (info.Equals(CultureInfo.InvariantCulture)) throw new CultureNotFoundException(culture);
        return info.Name;
    }

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,98}[a-z0-9])?$")]
    private static partial Regex SlugRegex();
}
