using System.Net;
using System.Text.Json;

namespace BobSite.Services.Entries;

/// <summary>What YouTube says about a video: its title, or why it can't be shown on the site.</summary>
public sealed record VideoLookup(string? Title, string? Error);

/// <summary>
/// Asks YouTube's public oEmbed service for a video's title when it is added in the page editor, and so also finds
/// videos that are private, deleted, or whose owner doesn't allow them to be played on other sites.
/// Only the video id is sent. Saving never depends on this: a video can be added with no title if YouTube can't be reached.
/// </summary>
public sealed class YouTubeLookup(HttpClient http, ILogger<YouTubeLookup> logger)
{
    public async Task<VideoLookup> LookupAsync(string id, CancellationToken ct)
    {
        if (!EntryJson.IsYouTubeId(id)) return new(null, "That isn't a YouTube video link.");

        var url = "https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + id);
        try
        {
            using var response = await http.GetAsync(url, ct);
            switch (response.StatusCode)
            {
                case HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden:
                    return new(null, "The owner of this video doesn't allow it to be played on other websites, so it can't be added.");
                case HttpStatusCode.NotFound or HttpStatusCode.BadRequest:
                    return new(null, "YouTube can't find this video. It may be private or deleted, or the link may be incomplete.");
            }
            if (!response.IsSuccessStatusCode) return new(null, null);

            await using var body = await response.Content.ReadAsStreamAsync(ct);
            using var json = await JsonDocument.ParseAsync(body, cancellationToken: ct);
            var title = json.RootElement.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            return new(ContentSanitizer.CleanText(title, EntryJson.MaxVideoTitleLength), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // YouTube couldn't be reached or answered oddly: add the video anyway, without a title.
            logger.LogInformation(ex, "YouTube lookup failed for video {VideoId}", id);
            return new(null, null);
        }
    }
}
