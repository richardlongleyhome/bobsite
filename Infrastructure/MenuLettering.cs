using System.Text.RegularExpressions;
using BobSite.Data.Entities;

namespace BobSite.Infrastructure;

/// <summary>
/// How the menu bar's lettering is drawn (Settings → Menu lettering): a style and two colours. The site's header carries the style
/// as data-menu-style (css/menu-style.css draws it) and /band.css sets the colours as --menu-text and --menu-edge.
/// </summary>
public static partial class MenuLettering
{
    /// <summary>The site's standard menu colours: off-white letters, amber for hover and the current page.</summary>
    public const string DefaultText = "#ecebe8", DefaultEdge = "#e8b04a";

    /// <summary>Each style, the key css/menu-style.css knows it by, and how Settings describes it.</summary>
    public static readonly IReadOnlyList<(MenuStyle Style, string Key, string Label, string Help)> Options =
    [
        (MenuStyle.Plain, "plain", "Plain", "Letters in the first colour; the page you're on, and the one under the pointer, in the second."),
        (MenuStyle.Shadow, "shadow", "Drop shadow", "Letters with a hard shadow in the second colour."),
        (MenuStyle.Outline, "outline", "Outline", "Letters with a thin outline in the second colour."),
        (MenuStyle.OutlineShadow, "outline-shadow", "Bold outline", "Bold letters with an outline in the second colour and a black shadow, like a sticker."),
        (MenuStyle.Glow, "glow", "Glow", "Letters with a soft glow in the second colour."),
    ];

    public static string KeyOf(MenuStyle style) => Options.FirstOrDefault(o => o.Style == style).Key ?? "plain";

    /// <summary>
    /// A colour from Settings as lower-case #rrggbb, or null if it isn't one (so it can't break out of /band.css).
    /// The # may be left off when typed.
    /// </summary>
    public static string? CleanColour(string? value)
    {
        var v = value?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        if (v[0] != '#') v = "#" + v;
        return HexColour().IsMatch(v) ? v.ToLowerInvariant() : null;
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColour();
}
