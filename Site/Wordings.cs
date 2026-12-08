namespace BobSite.Site;

/// <summary>One fixed string on a page that the band can reword and translate (see <see cref="Data.Entities.PageWording"/>).</summary>
/// <param name="Key">Stored name; never change it, or saved wording is lost.</param>
/// <param name="Label">What the admin sees next to the box.</param>
/// <param name="Default">Built-in English, used until the band writes its own.</param>
public sealed record WordingItem(string Key, string Label, string Default, int MaxLength = 300);

/// <summary>The fixed strings of each page that has any, in the order the admin lists them.</summary>
public static class Wordings
{
    public static class Subscribe
    {
        public const string Intro = "intro", EmailLabel = "emailLabel", Button = "button", Privacy = "privacy",
            ThankYou = "thankYou", NothingToSubscribe = "nothing", TickAPage = "tickAPage", EmailMissing = "emailMissing",
            EmailInvalid = "emailInvalid";

        public static readonly IReadOnlyList<WordingItem> Items =
        [
            new(Intro, "Above the list of pages", "Email me when something is added to:"),
            new(EmailLabel, "Email box label", "Email address"),
            new(Button, "Button", "Subscribe", 50),
            new(Privacy, "Note under the button", "We'll only use your email address to tell you about the pages you've ticked."),
            new(ThankYou, "Message after subscribing", "Thank you. You're on the mailing list."),
            new(NothingToSubscribe, "Message when no pages can be subscribed to", "There's nothing to subscribe to at the moment."),
            new(TickAPage, "Error: no page ticked", "Please tick at least one page."),
            new(EmailMissing, "Error: no email address", "Please enter your email address."),
            new(EmailInvalid, "Error: email address not valid", "Please enter a valid email address."),
        ];
    }

    /// <summary>The page's fixed strings, or none.</summary>
    public static IReadOnlyList<WordingItem> For(string pageKey) =>
        pageKey == PageKeys.Subscribe ? Subscribe.Items : [];

    /// <summary>Reads stored wording JSON (key → text). Unreadable JSON counts as none, so the page falls back to its defaults.</summary>
    public static Dictionary<string, string> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? []; }
        catch (System.Text.Json.JsonException) { return []; }
    }

    public static string Write(IReadOnlyDictionary<string, string> texts) => System.Text.Json.JsonSerializer.Serialize(texts);
}

/// <summary>A page's fixed strings in the visitor's language, each already falling back to the default language, then to the built-in English.</summary>
public sealed class WordingView(IReadOnlyDictionary<string, string> texts)
{
    public string this[string key] => texts.GetValueOrDefault(key, "");
}
