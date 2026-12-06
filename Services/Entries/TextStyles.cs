namespace BobSite.Services.Entries;

public sealed record FontChoice(string Name, string Stack);

public sealed record SizeChoice(string Name, string Value);

/// <summary>
/// Fonts and sizes the text editor offers. The sanitiser only keeps these exact values,
/// so this list is also the allow-list for saved content.
/// Fonts are common system fonts with fallbacks (the Content-Security-Policy only allows
/// fonts from this site, so web fonts would need to be added to wwwroot first).
/// </summary>
public static class TextStyles
{
    public static readonly IReadOnlyList<FontChoice> Fonts =
    [
        new("Arial", "Arial, Helvetica, sans-serif"),
        new("Verdana", "Verdana, Geneva, sans-serif"),
        new("Trebuchet", "\"Trebuchet MS\", Tahoma, sans-serif"),
        new("Georgia", "Georgia, \"Times New Roman\", serif"),
        new("Times", "\"Times New Roman\", Times, serif"),
        new("Courier", "\"Courier New\", Courier, monospace"),
        new("Impact", "Impact, Haettenschweiler, \"Arial Narrow Bold\", sans-serif"),
        new("Palatino", "\"Palatino Linotype\", Palatino, \"Book Antiqua\", serif"),
    ];

    /// <summary>Relative sizes, so text still scales on phones.</summary>
    public static readonly IReadOnlyList<SizeChoice> Sizes =
    [
        new("Small", "0.85rem"),
        new("Normal", "1rem"),
        new("Medium", "1.25rem"),
        new("Large", "1.5rem"),
        new("Extra large", "2rem"),
        new("Huge", "3rem"),
    ];

    private static readonly Dictionary<string, string> FontByKey =
        Fonts.ToDictionary(f => FontKey(f.Stack), f => f.Stack);

    /// <summary>Browsers re-quote and re-space font lists, so compare without quotes or spaces.</summary>
    private static string FontKey(string value) =>
        new string(value.Where(c => c is not ('"' or '\'') && !char.IsWhiteSpace(c)).ToArray()).ToLowerInvariant();

    /// <summary>Returns the canonical font stack if the value is one of ours, otherwise null.</summary>
    public static string? MatchFont(string value)
    {
        var key = FontKey(value);
        if (FontByKey.TryGetValue(key, out var stack)) return stack;
        // A browser may report just the first family (e.g. after pasting): accept it if it starts one of ours.
        return Fonts.FirstOrDefault(f => FontKey(f.Stack).Split(',')[0] == key)?.Stack;
    }

    /// <summary>The font's name for a stack from <see cref="Fonts"/> (e.g. "Georgia"); null for none or an unknown stack.</summary>
    public static string? NameOf(string? stack) => Fonts.FirstOrDefault(f => f.Stack == stack)?.Name;

    /// <summary>What visitors see when no default font is chosen: the site's own font.</summary>
    public const string StandardFontName = "Standard";

    public static string? MatchSize(string value)
    {
        var v = value.Trim().ToLowerInvariant();
        return Sizes.FirstOrDefault(s => s.Value == v)?.Value;
    }
}
