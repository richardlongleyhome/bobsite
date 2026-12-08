using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Services.Translation;
using BobSite.Site;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services;

/// <summary>Saving and translating content from the admin pages. All input is sanitised here.</summary>
public sealed class ContentAdminService(
    AppDbContext db,
    ITenantContext tenant,
    ITranslationService translator)
{
    public const int TitleMaxLength = 200;
    public const int LabelMaxLength = 200;
    public const int DescriptionMaxLength = 1000;

    public async Task SavePageTitleAsync(string pageKey, string culture, string? title)
    {
        EnsureCulture(culture);

        var row = await db.PageContents.FirstOrDefaultAsync(c => c.PageKey == pageKey && c.Culture == culture);
        if (row is null)
        {
            row = new PageContent { PageKey = pageKey, Culture = culture };
            db.PageContents.Add(row);
        }

        row.Title = ContentSanitizer.CleanText(title, TitleMaxLength);
        row.IsMachineTranslated = false; // a person has edited it
        row.UpdatedUtc = DateTime.UtcNow;

        await db.SaveChangesAsync();
    }

    /// <summary>Machine-translates a page title from the default culture into the given cultures (or all others).</summary>
    public async Task<int> TranslatePageTitleAsync(string pageKey, IEnumerable<string>? targetCultures = null, CancellationToken ct = default)
    {
        var source = tenant.Current.DefaultCulture;
        var src = await db.PageContents.AsNoTracking().FirstOrDefaultAsync(c => c.PageKey == pageKey && c.Culture == source, ct);
        if (src is null || src.Title.Length == 0)
            throw new TranslationFailedException("Add a title in the default language before translating.");

        var targets = ResolveTargets(targetCultures);
        var existing = await db.PageContents.Where(c => c.PageKey == pageKey && targets.Contains(c.Culture)).ToListAsync(ct);

        foreach (var culture in targets)
        {
            var title = (await translator.TranslateAsync([src.Title], source, culture, TextFormat.Plain, ct))[0];

            var row = existing.FirstOrDefault(c => c.Culture == culture);
            if (row is null)
            {
                row = new PageContent { PageKey = pageKey, Culture = culture };
                db.PageContents.Add(row);
            }

            row.Title = ContentSanitizer.CleanText(title, TitleMaxLength);
            row.IsMachineTranslated = true;
            row.UpdatedUtc = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return targets.Count;
    }

    /// <summary>
    /// Saves a page's fixed wording in one language. Only the page's own strings are kept (see <see cref="Wordings"/>);
    /// an empty box is stored as empty, so visitors get the default language's wording (or the built-in English) there.
    /// </summary>
    public async Task SaveWordingAsync(string pageKey, string culture, IReadOnlyDictionary<string, string?> submitted)
    {
        EnsureCulture(culture);
        var items = Wordings.For(pageKey);
        if (items.Count == 0) throw new ArgumentException($"Page '{pageKey}' has no wording.", nameof(pageKey));

        var texts = items.ToDictionary(i => i.Key, i => ContentSanitizer.CleanText(submitted.GetValueOrDefault(i.Key), i.MaxLength));
        await StoreWordingAsync(pageKey, culture, texts, isMachineTranslated: false);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Machine-translates a page's wording into the given languages (or all others). The source is the default language's
    /// wording, or the built-in English for any string the band hasn't written.
    /// </summary>
    public async Task<int> TranslateWordingAsync(string pageKey, IEnumerable<string>? targetCultures = null, CancellationToken ct = default)
    {
        var items = Wordings.For(pageKey);
        if (items.Count == 0) throw new ArgumentException($"Page '{pageKey}' has no wording.", nameof(pageKey));

        var source = tenant.Current.DefaultCulture;
        var saved = Wordings.Read((await db.PageWordings.AsNoTracking()
            .FirstOrDefaultAsync(w => w.PageKey == pageKey && w.Culture == source, ct))?.TextsJson);

        // Strings the band has written are in the default language; the rest are the built-in English.
        var written = items.Where(i => saved.GetValueOrDefault(i.Key) is { Length: > 0 }).ToList();
        var builtIn = items.Except(written).ToList();

        var targets = ResolveTargets(targetCultures);
        foreach (var culture in targets)
        {
            var texts = new Dictionary<string, string>();
            if (written.Count > 0)
            {
                var translated = await translator.TranslateAsync(written.Select(i => saved[i.Key]).ToList(), source, culture, TextFormat.Plain, ct);
                for (var n = 0; n < written.Count; n++) texts[written[n].Key] = n < translated.Count ? translated[n] : "";
            }
            if (builtIn.Count > 0)
            {
                // English to English needs no translation (a band whose default isn't English may still have English among its languages).
                var translated = culture.StartsWith("en", StringComparison.OrdinalIgnoreCase)
                    ? builtIn.Select(i => i.Default).ToList()
                    : await translator.TranslateAsync(builtIn.Select(i => i.Default).ToList(), "en", culture, TextFormat.Plain, ct);
                for (var n = 0; n < builtIn.Count; n++) texts[builtIn[n].Key] = n < translated.Count ? translated[n] : "";
            }

            var clean = items.ToDictionary(i => i.Key, i => ContentSanitizer.CleanText(texts.GetValueOrDefault(i.Key), i.MaxLength));
            await StoreWordingAsync(pageKey, culture, clean, isMachineTranslated: true);
        }

        await db.SaveChangesAsync(ct);
        return targets.Count;
    }

    private async Task StoreWordingAsync(string pageKey, string culture, IReadOnlyDictionary<string, string> texts, bool isMachineTranslated)
    {
        var row = await db.PageWordings.FirstOrDefaultAsync(w => w.PageKey == pageKey && w.Culture == culture);
        if (row is null)
        {
            row = new PageWording { PageKey = pageKey, Culture = culture };
            db.PageWordings.Add(row);
        }
        row.TextsJson = Wordings.Write(texts);
        row.IsMachineTranslated = isMachineTranslated;
        row.UpdatedUtc = DateTime.UtcNow;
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
                  ?? throw new TranslationFailedException("Add a label in the default language before translating.");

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
