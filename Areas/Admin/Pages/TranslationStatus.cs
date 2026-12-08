namespace BobSite.Areas.Admin.Pages;

public enum TranslationState { Missing, Manual, Machine, Outdated, Source }

/// <summary>
/// How up to date one language's version of something (a page title, an entry) is, and how the admin shows it.
/// One rule for every place that shows language badges.
/// </summary>
public static class TranslationStatus
{
    /// <param name="isSource">This is the default language, which the others are translated from.</param>
    /// <param name="hasText">This language has any text at all.</param>
    /// <param name="updatedUtc">When this language was last changed.</param>
    /// <param name="sourceUpdatedUtc">When the default language was last changed, or null if it has no text.</param>
    /// <param name="isMachineTranslated">This language was filled in by machine translation and not edited since.</param>
    public static TranslationState Of(bool isSource, bool hasText, DateTime updatedUtc, DateTime? sourceUpdatedUtc, bool isMachineTranslated) =>
        isSource ? TranslationState.Source
        : !hasText ? TranslationState.Missing
        // The default language changed after this one was written, so it may no longer match.
        : sourceUpdatedUtc is { } src && updatedUtc < src ? TranslationState.Outdated
        : isMachineTranslated ? TranslationState.Machine
        : TranslationState.Manual;

    /// <summary>Bootstrap badge class and label for a state.</summary>
    public static (string Css, string Label) Badge(TranslationState state) => state switch
    {
        TranslationState.Source => ("text-bg-primary", "source"),
        TranslationState.Manual => ("text-bg-success", "edited"),
        TranslationState.Machine => ("text-bg-info", "auto"),
        TranslationState.Outdated => ("text-bg-warning", "outdated"),
        _ => ("text-bg-light border", "missing"),
    };
}
