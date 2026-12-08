using BobSite.Data.Entities;
using BobSite.Services.Entries;

namespace BobSite.Areas.Admin.Pages.Content;

public static class EntryStatus
{
    /// <summary>Translation state of each language of an entry (entry.Texts must be loaded). See <see cref="TranslationStatus"/>.</summary>
    public static Dictionary<string, TranslationState> Languages(PageEntry entry, IReadOnlyList<string> cultures, string sourceCulture)
    {
        var source = entry.Texts.FirstOrDefault(t => t.Culture == sourceCulture);
        var result = new Dictionary<string, TranslationState>();
        foreach (var culture in cultures)
        {
            var row = entry.Texts.FirstOrDefault(t => t.Culture == culture);
            var hasText = row is not null && EntryJson.DeserializeTexts(row.ContentJson).Values.Any(v => v.Length > 0);
            result[culture] = TranslationStatus.Of(culture == sourceCulture, hasText, row?.UpdatedUtc ?? default,
                source?.UpdatedUtc, row?.IsMachineTranslated ?? false);
        }
        return result;
    }
}
