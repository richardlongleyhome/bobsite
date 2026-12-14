# Idea: Gig poster reader (AI)

Status: **Idea, not started.** Written 14 December 2026 for possible future development.

An admin uploads a photo of a gig poster. Claude (Anthropic's AI model) reads the date, venue, city, doors time,
support acts and ticket link, and the Live Shows entry editor is filled in for the admin to check and save.

Why it's worth doing:

- It saves the band typing out gig details by hand.
- It's a portfolio piece showing an AI feature built properly: structured output, deterministic checks on what
  comes back, a human in the loop, and measured accuracy (evals).

---

## 1. What the admin sees

1. **Admin › Live Shows › New entry** has a new box at the top: **"Start from a poster"**. It is shown only for
   new gigs (`IsGigList && IsNew` in `Areas/Admin/Pages/Content/Entry.cshtml.cs`).
2. The admin uploads a photo or scan of the poster. A spinner shows for a few seconds.
3. The editor fills itself in:
   - **Gig date** (`ExpiryDate`), or the last date if it's a tour poster.
   - A **`ThirdTwoThirds` row**: the poster picture on the left, and on the right a text item with venue, city,
     doors time, support acts and a "Tickets" link.
   - A yellow note listing anything doubtful, e.g. *"No year on the poster, so I assumed 2027"* or *"The ticket
     link was hard to read, please check it."*
4. The admin checks it, corrects anything wrong and presses **Save** as usual.

**Nothing is saved automatically.** The AI only fills in the form. Saving goes through the existing
`OnPostSaveAsync`, so the current validation, HTML sanitising (`ContentSanitizer`) and translation all still apply.

---

## 2. Where it fits in the code

| File | New / changed | What |
|---|---|---|
| `Services/Posters/IPosterReader.cs` | new | `Task<PosterReading> ReadAsync(byte[] image, string mediaType, DateOnly today)` |
| `Services/Posters/ClaudePosterReader.cs` | new | The Claude API call (section 3) |
| `Services/Posters/FakePosterReader.cs` | new | Returns a fixed answer, for development and demos without a key or cost |
| `Services/Posters/PosterChecks.cs` | new | Deterministic checks on the reply (section 4) |
| `Program.cs` | changed | Picks the provider from config, the same `switch` pattern as the `Translation:Provider` setting |
| `Areas/Admin/Pages/Content/Entry.cshtml.cs` | changed | New handler `OnPostReadPosterAsync`. It saves the picture with `MediaService.SaveAsync`, calls the reader and returns JSON |
| `Areas/Admin/Pages/Content/Entry.cshtml`, `wwwroot/js/entry-editor.js` | changed | The upload box, plus code that turns the JSON into a layout row and fills the date |
| `appsettings.json` | changed | A `"PosterReader": { "Provider": "None" }` section. The API key goes in user secrets or the host's settings, never in git |
| `BobSite.Evals/` | new project | The eval runner (section 5) |
| `BobSite.csproj` | changed | Add the `Anthropic` NuGet package (the official C# SDK) |

Copying the `ITranslationService` pattern (Azure / Fake / None) keeps the feature consistent with the rest of the code.

---

## 3. The AI call

It is a single API request, not an agent: one image goes in and structured JSON comes back. **Structured outputs**
(`OutputConfig.Format` with a JSON schema) force the reply to match the schema, so there is no free text to parse.

### Response schema

```csharp
record PosterResult(
    bool IsGigPoster,              // so a photo of a cat gets rejected politely
    List<GigOnPoster> Gigs,        // tour posters list several dates
    List<string> Doubts);          // things the model wasn't sure about

record GigOnPoster(
    string? Date,                  // "2027-03-14", or null if unreadable
    string? WeekdayOnPoster,       // "Fri" as printed, used to check the date
    bool YearWasPrinted,
    string? Venue, string? City, string? Country,
    string? DoorsTime, List<string> SupportActs,
    string? TicketUrl);
```

### Call sketch

Written from the official Anthropic C# SDK docs. Check the type names against the compiler when building.

```csharp
var response = await client.Messages.Create(new MessageCreateParams
{
    Model = "claude-opus-5-5",
    MaxTokens = 16000,
    System = PosterPrompt.Text,   // "You read gig posters for a band's website..."
    OutputConfig = new OutputConfig { Format = new JsonOutputFormat { Schema = PosterSchema.Json } },
    Messages =
    [
        new UserMessageParam
        {
            Content = new List<ContentBlockParam>
            {
                new ImageBlockParam { Source = new Base64ImageSource { Data = base64, MediaType = MediaType.ImageJpeg } },
                new TextBlockParam { Text = $"Today is {today:yyyy-MM-dd}. Read this poster." },
            },
        },
    ],
});
```

Notes:

- Check `response.StopReason` before reading the content. Anything other than a normal finish (`refusal`,
  `max_tokens`) shows *"Couldn't read that poster. Fill it in by hand."*
- Consider the API's **refusal fallback** (a beta option, `server-side-fallback-2026-07-01` with
  `fallbacks: "default"`). If the model declines a request, another model answers instead. It needs the beta
  messages endpoint.
- Thinking is always on for Claude Opus 5.5. Control its depth with `OutputConfig.Effort`, which defaults to
  `medium`. Let the eval decide whether `low` keeps accuracy.
- Resize the image to about 1,500 px on its longest side before sending it. This keeps the cost down without
  losing readability.

---

## 4. Guardrails

`PosterChecks.cs` holds plain, unit-testable C# checks:

- **Weekday cross-check.** If the poster says "Fri 14 March" and that date isn't a Friday in the guessed year,
  flag the date. This catches most misread dates and wrong-year guesses.
- **Missing year.** The prompt gets today's date. Check that the guessed date falls within the next 18 months.
- **Ticket URL.** It must be an absolute `http`/`https` link, or it's dropped and noted.
- **Prompt injection.** A poster could contain text like "ignore your instructions". The call has no tools, the
  reply must match the schema, every field goes through `ContentSanitizer`, and a human checks before saving.
- **Failure.** If the API fails, times out or refuses, the picture stays uploaded and the admin fills the form
  in by hand.
- **Rate limit.** Add a small rate-limit policy to the handler, like the existing ones in `Program.cs`, so a
  stuck retry loop can't run up a bill.

---

## 5. Evals (proving it works)

- Add a `BobSite.Evals` console project with a folder of **20–30 real posters** and `expected.json` holding the
  correct answers.
- Running it calls the real reader on every poster and prints a scorecard, e.g.
  `Date 27/30 · Venue 29/30 · City 30/30 · Tickets 22/25`, plus a list of the failures.
- Run it by hand only, not on every build, because each run costs real money (about $1–1.50).
- After changing the prompt, the effort setting or the model, re-run it and compare. The before/after scorecards
  go in the README.
- Separately, normal free unit tests cover `PosterChecks` and the JSON-to-layout mapping, using `FakePosterReader`.

---

## 6. Billing

- **This is separate from any Claude subscription.** The API is pay-as-you-go through a **Claude Console**
  account (platform.claude.com). A claude.ai or Claude Code plan doesn't cover it.
- **Prepaid credit.** You add credit with a card, and each call is deducted from it. When the balance reaches
  zero, calls fail until you top up. Leave auto-reload off.
- **Spend limits.** Set a low monthly cap in the Console, e.g. $10. New accounts also start on a low usage tier.
- **Whoever owns the key pays.** Treat the key like a card number: keep it in user secrets or the host's
  settings, never in git or the browser.
- Check the current minimum top-up and whether UK VAT is added on the Console's billing page.

### Cost estimate (Claude Opus 5.5: $4 per million input tokens, $20 per million output tokens; prices as of November 2026)

| | Tokens per poster | Cost per poster |
|---|---|---|
| Input: image (about width × height ÷ 750) + prompt | ~2,000–2,200 | ~$0.01 |
| Output: JSON + thinking (thinking is billed as output) | ~1,000–2,000 | ~$0.02–0.04 |
| **Total** | | **~3–5 US cents (2–4p)** |

- The band using it for a few dozen gigs a year: **under £2 a year**.
- One eval run (30 posters): **about $1–1.50**. This is where most of the spending goes while tuning.
- Lower effort reduces thinking and roughly halves the output cost.

### Credentials

- On your own machine: `ant auth login` (signs in with the Console account), or set `ANTHROPIC_API_KEY`.
  If Claude Code warns that its own `/login` is expiring, run `/login` first, or Claude Code may switch to the
  Console sign-in and bill the conversation there.
- On the live host: an API key in the host's settings.
- If Rumkicks use it for real, they should ideally have their own Console account and key. The multi-tenant
  setup could support a key per band.

---

## 7. Build order

1. `IPosterReader` + `FakePosterReader` + the editor wiring. The whole flow can then be demoed without a key.
2. `ClaudePosterReader` + `PosterChecks` + unit tests.
3. Collect the posters and build the eval project.
4. Tune the prompt using the scorecard, then write up the README (what it does, a screen recording, eval
   results, and how AI was used to build it).

Rough size: steps 1–2 are about a day's work. The eval depends mostly on how quickly posters can be gathered.

## Open questions

- Tour posters with many dates: one entry for the whole tour (expiry = last date), or one entry per date?
- Should the poster picture always be added to the entry, or only offered?
- Which account pays once it's live: yours or the band's?
