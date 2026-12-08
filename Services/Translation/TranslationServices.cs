using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace BobSite.Services.Translation;

public enum TextFormat { Plain, Html }

/// <summary>Machine translation provider. Swap implementations via "Translation:Provider" in appsettings.</summary>
public interface ITranslationService
{
    bool IsConfigured { get; }
    string ProviderName { get; }

    Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string fromCulture, string toCulture, TextFormat format, CancellationToken ct = default);
}

/// <summary>
/// A translation couldn't be done. The message is written for the admin and is safe to show them;
/// technical detail (status codes, the provider's reply) is logged where the failure happens, never put in the message.
/// </summary>
public sealed class TranslationFailedException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class TranslationOptions
{
    public const string Section = "Translation";

    /// <summary>"Azure", "Fake" (development: prefixes text with the language code), or "None".</summary>
    public string Provider { get; set; } = "None";

    public AzureTranslatorOptions Azure { get; set; } = new();
}

public sealed class AzureTranslatorOptions
{
    public string Endpoint { get; set; } = "https://api.cognitive.microsofttranslator.com";
    public string? Key { get; set; }
    public string? Region { get; set; }
}

public sealed class NullTranslationService : ITranslationService
{
    public bool IsConfigured => false;
    public string ProviderName => "None";

    public Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string fromCulture, string toCulture, TextFormat format, CancellationToken ct = default) =>
        // Translation:Provider is "None" (or missing) in appsettings.
        throw new TranslationFailedException("Machine translation isn't set up on this site.");
}

/// <summary>For development without an API key: marks text so the translation flow can be tested.</summary>
public sealed class FakeTranslationService : ITranslationService
{
    public bool IsConfigured => true;
    public string ProviderName => "Fake (development)";

    public Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string fromCulture, string toCulture, TextFormat format, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(texts.Select(t => string.IsNullOrEmpty(t) ? t : $"[{toCulture}] {t}").ToList());
}

/// <summary>
/// Azure AI Translator (free tier: 2 million characters/month).
/// https://learn.microsoft.com/azure/ai-services/translator/
/// </summary>
public sealed class AzureTranslationService(HttpClient http, IOptions<TranslationOptions> options, ILogger<AzureTranslationService> logger) : ITranslationService
{
    private readonly AzureTranslatorOptions _options = options.Value.Azure;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.Key);
    public string ProviderName => "Azure AI Translator";

    public async Task<IReadOnlyList<string>> TranslateAsync(IReadOnlyList<string> texts, string fromCulture, string toCulture, TextFormat format, CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            logger.LogWarning("Azure Translator is selected but Translation:Azure:Key is empty.");
            throw new TranslationFailedException("Machine translation isn't set up on this site.");
        }
        if (texts.Count == 0) return [];

        try
        {
            return await SendAsync(texts, fromCulture, toCulture, format, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                   || (ex is TaskCanceledException && !ct.IsCancellationRequested)) // a timeout, not the admin leaving the page
        {
            logger.LogWarning(ex, "Azure Translator could not be reached or gave an unreadable reply ({From} to {To}).", fromCulture, toCulture);
            throw new TranslationFailedException("The translation service couldn't be reached. Please try again in a few minutes.", ex);
        }
    }

    private async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> texts, string fromCulture, string toCulture, TextFormat format, CancellationToken ct)
    {

        var url = $"{_options.Endpoint.TrimEnd('/')}/translate?api-version=3.0" +
                  $"&from={Uri.EscapeDataString(fromCulture)}&to={Uri.EscapeDataString(toCulture)}" +
                  $"&textType={(format == TextFormat.Html ? "html" : "plain")}";

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(texts.Select(t => new { Text = t ?? "" })),
        };
        request.Headers.Add("Ocp-Apim-Subscription-Key", _options.Key);
        if (!string.IsNullOrWhiteSpace(_options.Region))
            request.Headers.Add("Ocp-Apim-Subscription-Region", _options.Region);

        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            // The reply can name the account, region or quota: log it, show the admin only a plain message.
            var detail = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning("Azure Translator refused a request ({From} to {To}): {Status} {Detail}",
                fromCulture, toCulture, (int)response.StatusCode, detail);
            throw new TranslationFailedException((int)response.StatusCode == 429
                ? "The translation service is busy or this month's free allowance is used up. Please try again later."
                : "The translation service didn't accept the request. Please try again later.");
        }

        var result = await response.Content.ReadFromJsonAsync<List<AzureResult>>(ct) ?? [];
        return result.Select(r => r.Translations.FirstOrDefault()?.Text ?? "").ToList();
    }

    private sealed record AzureResult([property: JsonPropertyName("translations")] List<AzureTranslation> Translations);
    private sealed record AzureTranslation([property: JsonPropertyName("text")] string Text, [property: JsonPropertyName("to")] string To);
}
