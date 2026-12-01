using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services.Translation;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services;

/// <summary>Saving and translating content from the admin pages. All input is sanitised here.</summary>
public sealed class ContentAdminService(
    AppDbContext db,
    ITenantContext tenant,
    ContentSanitizer sanitizer,
    ITranslationService translator)
{
    public const int TitleMaxLength = 200;
    public const int LabelMaxLength = 200;
    public const int DescriptionMaxLength = 1000;

    public async Task SavePageContentAsync(string pageKey, string culture, string? title, string? bodyHtml)
    {
        EnsureCulture(culture);

        var row = await db.PageContents.FirstOrDefaultAsync(c => c.PageKey == pageKey && c.Culture == culture);
        if (row is null)
        {
            row = new PageContent { PageKey = pageKey, Culture = culture };
            db.PageContents.Add(row);
        }

        row.Title = ContentSanitizer.CleanText(title, TitleMaxLength);
        row.BodyHtml = sanitizer.Sanitize(bodyHtml);
        row.IsMachineTranslated = false; // a person has edited it
        row.UpdatedUtc = DateTime.UtcNow;

        await db.SaveChangesAsync();
    }

    /// <summary>Machine-translates a page from the default culture into the given cultures (or all others).</summary>
    public async Task<int> TranslatePageAsync(string pageKey, IEnumerable<string>? targetCultures = null, CancellationToken ct = default)
    {
        var source = tenant.Current.DefaultCulture;
        var src = await db.PageContents.AsNoTracking().FirstOrDefaultAsync(c => c.PageKey == pageKey && c.Culture == source, ct)
                  ?? throw new InvalidOperationException("Add content in the default language before translating.");

        var targets = ResolveTargets(targetCultures);
        var existing = await db.PageContents.Where(c => c.PageKey == pageKey && targets.Contains(c.Culture)).ToListAsync(ct);

        foreach (var culture in targets)
        {
            var title = (await translator.TranslateAsync([src.Title], source, culture, TextFormat.Plain, ct))[0];
            var body = string.IsNullOrWhiteSpace(src.BodyHtml)
                ? ""
                : (await translator.TranslateAsync([src.BodyHtml], source, culture, TextFormat.Html, ct))[0];

            var row = existing.FirstOrDefault(c => c.Culture == culture);
            if (row is null)
            {
                row = new PageContent { PageKey = pageKey, Culture = culture };
                db.PageContents.Add(row);
            }

            row.Title = ContentSanitizer.CleanText(title, TitleMaxLength);
            row.BodyHtml = sanitizer.Sanitize(body); // never trust external output either
            row.IsMachineTranslated = true;
            row.UpdatedUtc = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return targets.Count;
    }

    public async Task SaveShopLinkTextAsync(ShopLink link, string culture, string? label, string? description)
    {
        EnsureCulture(culture);

        var row = link.Translations.FirstOrDefault(t => t.Culture == culture);
        if (row is null)
        {
            row = new ShopLinkTranslation { Culture = culture, BandId = link.BandId };
            link.Translations.Add(row);
        }

        row.Label = ContentSanitizer.CleanText(label, LabelMaxLength);
        row.Description = ContentSanitizer.CleanText(description, DescriptionMaxLength);
        row.IsMachineTranslated = false;
        row.UpdatedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task<int> TranslateShopLinkAsync(ShopLink link, IEnumerable<string>? targetCultures = null, CancellationToken ct = default)
    {
        var source = tenant.Current.DefaultCulture;
        var src = link.Translations.FirstOrDefault(t => t.Culture == source)
                  ?? throw new InvalidOperationException("Add a label in the default language before translating.");

        var targets = ResolveTargets(targetCultures);
        foreach (var culture in targets)
        {
            var translated = await translator.TranslateAsync([src.Label, src.Description], source, culture, TextFormat.Plain, ct);

            var row = link.Translations.FirstOrDefault(t => t.Culture == culture);
            if (row is null)
            {
                row = new ShopLinkTranslation { Culture = culture, BandId = link.BandId };
                link.Translations.Add(row);
            }

            row.Label = ContentSanitizer.CleanText(translated[0], LabelMaxLength);
            row.Description = ContentSanitizer.CleanText(translated[1], DescriptionMaxLength);
            row.IsMachineTranslated = true;
            row.UpdatedUtc = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return targets.Count;
    }

    private List<string> ResolveTargets(IEnumerable<string>? requested)
    {
        var others = tenant.Current.Cultures.Where(c => c != tenant.Current.DefaultCulture);
        return requested is null ? others.ToList() : others.Intersect(requested).ToList();
    }

    private void EnsureCulture(string culture)
    {
        if (!tenant.Current.Cultures.Contains(culture))
            throw new ArgumentException($"Language '{culture}' is not enabled for this site.", nameof(culture));
    }
}
