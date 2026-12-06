using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using BobSite.Services.Entries;
using Ganss.Xss;

namespace BobSite.Services;

/// <summary>
/// Strips anything dangerous (scripts, event handlers, javascript: URLs...) from admin-entered
/// HTML. All rich content is sanitised before it is saved, so it is safe to output with Html.Raw.
/// Everything else is plain text and encoded by Razor as normal.
///
/// Inline styles are limited to the editor's own formatting: a colour, one of the fonts and sizes
/// in <see cref="TextStyles"/>, and text alignment. Any other style, or any other value, is dropped.
/// </summary>
public sealed partial class ContentSanitizer
{
    private readonly HtmlSanitizer _sanitizer;

    public ContentSanitizer()
    {
        _sanitizer = new HtmlSanitizer();

        _sanitizer.AllowedTags.Clear();
        foreach (var tag in new[]
                 {
                     "p", "br", "hr", "strong", "b", "em", "i", "u", "s", "small", "sub", "sup",
                     "h2", "h3", "h4", "h5", "h6", "blockquote", "ul", "ol", "li",
                     "a", "img", "figure", "figcaption", "span", "div",
                     "table", "thead", "tbody", "tr", "th", "td",
                 })
            _sanitizer.AllowedTags.Add(tag);

        _sanitizer.AllowedAttributes.Clear();
        foreach (var attr in new[] { "href", "title", "src", "alt", "width", "height", "colspan", "rowspan", "style" })
            _sanitizer.AllowedAttributes.Add(attr);

        _sanitizer.AllowedCssProperties.Clear();
        foreach (var prop in new[] { "color", "font-family", "font-size", "text-align" })
            _sanitizer.AllowedCssProperties.Add(prop);

        _sanitizer.AllowedSchemes.Clear();
        _sanitizer.AllowedSchemes.Add("https");
        _sanitizer.AllowedSchemes.Add("mailto");

        _sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is not IElement el) return;

            // Web links in content open safely in a new tab. Email (mailto:) links open in place,
            // as a new tab would just be left empty once the email program opens.
            if (el.TagName == "A" && el.GetAttribute("href") is { } href)
            {
                if (href.TrimStart().StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                {
                    el.RemoveAttribute("target");
                    el.RemoveAttribute("rel");
                }
                else
                {
                    el.SetAttribute("target", "_blank");
                    el.SetAttribute("rel", "noopener noreferrer");
                }
            }

            if (el.GetAttribute("style") is { } style)
            {
                var cleaned = CleanStyle(style);
                if (cleaned.Length == 0) el.RemoveAttribute("style");
                else el.SetAttribute("style", cleaned);
            }
        };
        _sanitizer.AllowedAttributes.Add("target");
        _sanitizer.AllowedAttributes.Add("rel");
    }

    public string Sanitize(string? html) =>
        string.IsNullOrWhiteSpace(html) ? "" : _sanitizer.Sanitize(html).Trim();

    /// <summary>Keeps only the editor's own style values (see class remarks).</summary>
    public static string CleanStyle(string style)
    {
        var result = new StringBuilder();
        foreach (var declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var colon = declaration.IndexOf(':');
            if (colon <= 0) continue;
            var name = declaration[..colon].Trim().ToLowerInvariant();
            var value = declaration[(colon + 1)..].Trim();
            if (value.EndsWith("!important", StringComparison.OrdinalIgnoreCase)) value = value[..^"!important".Length].Trim();

            string? safe = name switch
            {
                "color" => ColorRegex().IsMatch(value) ? value.ToLowerInvariant() : null,
                "font-family" => TextStyles.MatchFont(value),
                "font-size" => TextStyles.MatchSize(value),
                "text-align" => value.ToLowerInvariant() is "left" or "center" or "right" or "justify" ? value.ToLowerInvariant() : null,
                _ => null,
            };
            if (safe is not null) result.Append(name).Append(": ").Append(safe).Append("; ");
        }
        return result.ToString().TrimEnd();
    }

    /// <summary>Normalises a single-line plain-text field. Output is still HTML-encoded by Razor.</summary>
    public static string CleanText(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var collapsed = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return collapsed.Length > maxLength ? collapsed[..maxLength] : collapsed;
    }

    /// <summary>Accepts only absolute https URLs.</summary>
    public static bool IsSafeExternalUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host);

    /// <summary>Plain text from sanitised HTML, for previews in the admin.</summary>
    public static string ToPlainText(string html, int maxLength)
    {
        var text = TagRegex().Replace(html.Replace("</p>", " ").Replace("<br>", " "), "");
        text = System.Net.WebUtility.HtmlDecode(text);
        return CleanText(text, maxLength);
    }

    /// <summary>The colour in lower case if it is one the editor produces (see <see cref="ColorRegex"/>), otherwise null.</summary>
    public static string? MatchColor(string value)
    {
        var v = value.Trim();
        return ColorRegex().IsMatch(v) ? v.ToLowerInvariant() : null;
    }

    // #rgb, #rrggbb, rgb(r, g, b) or rgba(r, g, b, a): what colour pickers and browsers produce.
    [GeneratedRegex(@"^(#[0-9a-fA-F]{3}|#[0-9a-fA-F]{6}|rgba?\(\s*\d{1,3}\s*,\s*\d{1,3}\s*,\s*\d{1,3}\s*(,\s*(0|1|0?\.\d+)\s*)?\))$")]
    private static partial Regex ColorRegex();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagRegex();
}
