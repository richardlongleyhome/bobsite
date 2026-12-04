using BobSite.Data.Entities;
using BobSite.Services.Entries;

namespace BobSite.Areas.Admin.Pages.Content;

public static class EntryStatus
{
    /// <summary>Translation state of each language of an entry (entry.Texts must be loaded).</summary>
    public static Dictionary<string, TranslationState> Languages(PageEntry entry, IReadOnlyList<string> cultures, string sourceCulture)
    {
        var source = entry.Texts.FirstOrDefault(t => t.Culture == sourceCulture);
        var result = new Dictionary<string, TranslationState>();
        foreach (var culture in cultures)
        {
            var row = entry.Texts.FirstOrDefault(t => t.Culture == culture);
            result[culture] = culture == sourceCulture ? TranslationState.Source
                : row is null || EntryJson.DeserializeTexts(row.ContentJson).Values.All(v => v.Length == 0) ? TranslationState.Missing
                : source is not null && row.UpdatedUtc < source.UpdatedUtc ? TranslationState.Outdated
                : row.IsMachineTranslated ? TranslationState.Machine
                : TranslationState.Manual;
        }
        return result;
    }

    public static (string Css, string Label) Badge(TranslationState state) => state switch
    {
        TranslationState.Source => ("text-bg-primary", "source"),
        TranslationState.Manual => ("text-bg-success", "edited"),
        TranslationState.Machine => ("text-bg-info", "auto"),
        TranslationState.Outdated => ("text-bg-warning", "outdated"),
        _ => ("text-bg-light border", "missing"),
    };
}
