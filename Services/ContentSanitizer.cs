using Ganss.Xss;

namespace BobSite.Services;

/// <summary>
/// Strips anything dangerous (scripts, event handlers, javascript: URLs, styles...) from
/// admin-entered HTML. All rich content is sanitised before it is saved, so it is safe
/// to output with Html.Raw. Everything else is plain text and encoded by Razor as normal.
/// </summary>
public sealed class ContentSanitizer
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
        foreach (var attr in new[] { "href", "title", "src", "alt", "width", "height", "colspan", "rowspan" })
            _sanitizer.AllowedAttributes.Add(attr);

        _sanitizer.AllowedCssProperties.Clear();
        _sanitizer.AllowedSchemes.Clear();
        _sanitizer.AllowedSchemes.Add("https");
        _sanitizer.AllowedSchemes.Add("mailto");

        // Links in content open safely in a new tab.
        _sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is AngleSharp.Dom.IElement { TagName: "A" } a && a.HasAttribute("href"))
            {
                a.SetAttribute("target", "_blank");
                a.SetAttribute("rel", "noopener noreferrer");
            }
        };
        _sanitizer.AllowedAttributes.Add("target");
        _sanitizer.AllowedAttributes.Add("rel");
    }

    public string Sanitize(string? html) =>
        string.IsNullOrWhiteSpace(html) ? "" : _sanitizer.Sanitize(html).Trim();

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
}
