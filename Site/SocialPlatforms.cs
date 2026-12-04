namespace BobSite.Site;

/// <param name="Key">Stable identifier stored in the database.</param>
/// <param name="Hosts">Web addresses a link for this platform may point to (subdomains such as www. are allowed).</param>
/// <param name="Icon">Inner SVG markup for a 24×24 line icon drawn in currentColor (written here, never user input).</param>
public sealed record SocialPlatform(string Key, string Name, string[] Hosts, string Placeholder, string Icon)
{
    /// <summary>True if the URL is https and points at one of this platform's sites.</summary>
    public bool Accepts(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && Hosts.Any(h => uri.Host.Equals(h, StringComparison.OrdinalIgnoreCase)
                          || uri.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// The social media sites a band can link to, in the order they are shown. To offer another
/// (e.g. TikTok, Bandcamp), add it here: it appears in the admin and in the site footer automatically.
/// </summary>
public static class SocialPlatforms
{
    public static readonly IReadOnlyList<SocialPlatform> All =
    [
        new("instagram", "Instagram", ["instagram.com"], "https://www.instagram.com/yourband",
            """<rect x="3" y="3" width="18" height="18" rx="5"/><circle cx="12" cy="12" r="4.2"/><circle cx="17.3" cy="6.7" r="1.1" fill="currentColor" stroke="none"/>"""),
        new("youtube", "YouTube", ["youtube.com", "youtu.be"], "https://www.youtube.com/@yourband",
            """<rect x="2.5" y="5.5" width="19" height="13" rx="4"/><path d="M10 9.2v5.6l4.8-2.8z" fill="currentColor" stroke="none"/>"""),
        new("spotify", "Spotify", ["spotify.com", "spotify.link"], "https://open.spotify.com/artist/...",
            """<circle cx="12" cy="12" r="9.5"/><path d="M7 9.6c3.4-1 7.2-.7 10.2 1"/><path d="M7.6 12.6c2.8-.8 5.8-.5 8.2.9"/><path d="M8.2 15.4c2.2-.6 4.4-.4 6.2.7"/>"""),
        new("facebook", "Facebook", ["facebook.com", "fb.com", "fb.me"], "https://www.facebook.com/yourband",
            """<circle cx="12" cy="12" r="9.5"/><path d="M15.2 7.6h-1.4c-1.3 0-2 .8-2 2.1v11.8"/><path d="M9 12.6h5.6"/>"""),
        new("x", "X (Twitter)", ["x.com", "twitter.com"], "https://x.com/yourband",
            """<path d="M4.5 4h4.2l10.8 16h-4.2z"/><path d="M19.5 4l-6.3 7.1"/><path d="M10.8 12.9 4.5 20"/>"""),
    ];

    private static readonly Dictionary<string, SocialPlatform> ByKey = All.ToDictionary(p => p.Key);

    public static bool TryGet(string key, out SocialPlatform platform) => ByKey.TryGetValue(key, out platform!);
}
