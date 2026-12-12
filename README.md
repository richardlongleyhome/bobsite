# BobSite

Multi-band website. One app and one database serve many bands; each band is reached on its own
domain (e.g. `rumkicks.com`) and looks to visitors like an entirely separate site.

ASP.NET Core Razor Pages (.NET 10), EF Core + SQL Server, ASP.NET Core Identity.

Requirements and their status: [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md).

## Running locally

```
dotnet run --launch-profile https
```

On first run in Development the app creates the database and the **Rumkicks** band on `localhost` (languages en/de/fr),
and opens the admin at `/admin`.

**Development auto-login (temporary):** `DevSite` in `appsettings.Development.json` creates an admin account
(`richard@rumkicks.local`, no password) and signs every request on localhost in as it, so account security can be
tested later. It only works in the Development environment (the middleware refuses to run anywhere else); "Sign out"
signs you straight back in. Set `"AutoLogin": false` to test real sign-in: the console then prints a one-time
registration link while the band has no admin with a password. An older database with the Phase 1 "Demo Band"
has that band renamed to Rumkicks, keeping its content. `DevSite:Languages` (English and Korean) only applies when
the band is first created; after that, languages are managed in Admin → Settings.

To view another band on localhost, add `?band={slug}` to any URL (Development only; remembered in a cookie).

## Managing bands (server-side commands)

```
dotnet run -- add-band --name "The Rumkicks" --slug rumkicks --domains rumkicks.com,www.rumkicks.com --languages en,de
dotnet run -- create-invite --band rumkicks [--email someone@example.com] [--days 7]
dotnet run -- list-bands
```

The first language listed is the default (source) language. `www.` is matched automatically if only the bare domain is registered.
Point each domain's DNS at the server; the app picks the band from the request's host name.

## How it fits together

| Area | Where |
|---|---|
| Band resolution from host name | `Tenancy/` (`TenantResolutionMiddleware`, `TenantStore`) |
| Automatic `BandId` filtering on every query, and stamping on insert | `Data/AppDbContext.cs` (`IBandScoped`) |
| The list of pages and the menu structure | `Site/SiteMap.cs` |
| Public pages | `Pages/` (all derive from `BandPageModel`) |
| Admin (login required) | `Areas/Admin/Pages/` |
| Language choice (cookie, then browser, then band default) | `Localization/BandCultureMiddleware.cs` |
| Machine translation | `Services/Translation/` |
| Background images | `/band.css` endpoint + `wwwroot/css/site.css` (`.site-bg`) |
| Page editor (entries, rows, items) | `Services/Entries/`, `Areas/Admin/Pages/Content/Entry.cshtml`, `wwwroot/js/entry-editor.js` |
| Uploaded pictures | `Services/Media/MediaService.cs`, served at `/media/{file}` |
| Social media icons (platforms, icons) | `Site/SocialPlatforms.cs`, `Services/SocialLinkService.cs` |

**Adding a page in a later phase:** add it to `SiteMap.All`, create the Razor page deriving from `BandPageModel`.
It's provisioned for every band at startup and appears in the admin automatically.

## Page editor

Every page's body is a list of **entries**, built in Admin → Pages → *page* → **Add entry**. An entry is a table of rows;
each row holds 1, 2 or 3 items (text, a picture or a gallery) in one of five layouts: full width, halves, 1/3 + 2/3, 2/3 + 1/3, or thirds.
On phones the items in a row stack.

- **Text**: font, size, colour, bold/italic/underline, alignment, lists and links. Fonts and sizes are a fixed list
  (`Services/Entries/TextStyles.cs`), which is also the sanitiser's allow-list. Pasted text arrives unformatted.
- **Pictures** are resized in the browser before upload (the file on the user's device is never touched), which also strips
  camera data such as GPS location. Stored under `Uploads:Path` (default `App_Data/uploads/{bandId}/`, outside wwwroot), and
  only served on the owning band's domain. Back this folder up along with the database.
- **Galleries**: a grid of photo thumbnails; clicking one opens the full photo with previous/next arrows (also keyboard
  arrows and swiping), in `wwwroot/js/site.js`. Only in a one-item row or the 2/3 part of a two-item row
  (`EntryJson.GalleryAllowed`, mirrored in the editor). In a one-item row a gallery has an optional heading (left, centre or
  right; translated like text). With the cursor in the heading, the toolbar's font, size, colour, alignment and Clear apply to the
  whole heading (`EntryItem.HeadingColor/HeadingFont/HeadingSize`, checked against the same allow-lists as text). Several photos can be chosen at once; each is resized in the browser to at most 1600 px on its
  longest side, plus a thumbnail (400 px on its shortest side), and both are uploaded. Up to 200 photos per gallery.
- **Translation**: the layout is shared by all languages; only text is translated (per item). *Save & auto-translate* translates
  every language; each language tab also has its own button.
- **Order**: per page, either manual (new entries at the end; arrows in the entries grid) or by posted/expiry date.
  Defaults: News newest first; everything else manual.
- **Expiry**: an expired entry is hidden.
- **Gigs** are entered once under **Live Shows**, each with a required gig date (for a tour, the last night). On the site,
  Live Shows is one menu link to a page with an **Upcoming / Past** toggle: Upcoming lists gigs soonest first; once a gig's
  day is over it moves to Past automatically, most recent first. These orders are fixed.


## Translation

Content is written in the band's default language. In the admin, **Auto-translate** fills the other languages;
each translation can then be edited by hand (it's then marked *edited* rather than *auto*). If the source text
changes later, translations are flagged *outdated*. Everything is stored in the database (`PageContents`, `ShopLinkTranslations`).

Set the provider in `appsettings.json`:

```json
"Translation": { "Provider": "Azure", "Azure": { "Key": "...", "Region": "westeurope" } }
```

`Fake` (the Development default) just prefixes text with `[de]` etc. so the flow can be tested without a key.
`None` disables the buttons. Keep the key out of source control: use `dotnet user-secrets` locally and environment variables in production.

## Security

- **Admin path** is `/admin` by default; change `Admin:Path` to something less guessable. Admin responses send `noindex` and `no-store`.
- **No public registration.** Invites are single-use, expire, and can be tied to an email. Only a SHA-256 hash of the 256-bit code is stored (a hash rather than reversible encryption, so a database leak doesn't reveal usable links).
- Users belong to one band and can only sign in on that band's domain (checked at login and on every admin request).
- Passwords: 12+ characters; lockout after 5 failures for 15 minutes; login/registration are rate-limited per IP.
- Cookies are HttpOnly, SameSite=Strict, and Secure outside Development. Antiforgery tokens are required on all posts.
- **XSS:** rich content is sanitised on save with an allow-list (HtmlSanitizer), including machine-translation output. Everything else is HTML-encoded by Razor. A strict Content-Security-Policy blocks inline scripts and `<style>` elements; inline style *attributes* are allowed only so the page editor's text colour/font/size work, and the sanitiser keeps nothing but those exact properties and values. Loosen it in `Infrastructure/Security.cs` when adding embeds (YouTube, Spotify, etc.).
- Data-protection keys are stored in the database, so sign-ins survive restarts and work across servers.

## Phase 1 status

Done: multi-band framework, responsive layout with landscape/portrait backgrounds, menu, all pages with
on/off switches, per-language content editing with auto-translation, shop links (open in a new tab),
language selector, secure admin login, invite-only registration, users and invites admin.

## Social media icons

There is no Social Media page. Instead, icons for Instagram, YouTube, Spotify, Facebook and X/Twitter sit in the footer of
every page, which stays pinned to the bottom of the screen on long pages. Admin → Social media has a "Show" tick box and an
address per platform. Ticked icons with an address open that page in a new tab; a ticked icon with no address yet links to
the home page; unticked icons are hidden. Each address must be https and on that platform's own site (e.g. instagram.com),
which catches pasting a link into the wrong box. Icons are simple line drawings in the site's colours, defined in
`Site/SocialPlatforms.cs`; adding a platform there (e.g. TikTok) adds it everywhere.

## Getting to the admin

The admin area is at `/admin` (configurable with `Admin:Path`). Every page in it, except sign-in and register, requires
signing in as an admin of that band; anyone else, including someone who just types the address, is sent to the sign-in
page. Signed-in admins also see an "Admin" link at the end of the site menu; nobody else does, and pages showing it are
sent with `Cache-Control: private, no-store` so they are never cached for another visitor. With development auto-login
on, every visitor on localhost is signed in as the admin, so set `DevSite:AutoLogin` to false to see the site as the public will.
The admin's "View site" link opens the site in the same tab, so the two links move back and forth between them. Only admins
sign in; there are no visitor accounts.

The admin shows the band's background picture faintly behind a mostly white layer. Messages and "are you sure?" questions
appear as the admin's own boxes (`AdminUi` in `wwwroot/js/admin.js`) rather than the browser's plain pop-ups; a button with
`data-confirm="…"` asks first, using the button's own label as the OK button.

## Background picture

Set per band in Admin → Settings → Background: one picture used on every screen, and optionally a different one for phones
(used on screens taller than they are wide). A black layer always covers it so white text stays readable; its darkness is
a slider from 50% (the lightest allowed) to 90%, default 70%. "Keep in view" (top / middle / bottom) chooses which part of a tall
picture stays visible when a wide screen crops it. Chosen pictures are resized in the browser (longest side at most
2560 px, JPEG) and stripped of camera data before upload, then stored like page editor pictures. `/band.css` gives each band
its pictures and darkness as CSS variables, so the security policy needs no inline styles.

## Game page (Rumkicks only)

`/game` shows the "Don't Touch My Head" browser game, which is developed in its own folder (`repos/game`) and copied into
`wwwroot/games/yeawon/`: `game.js`, `music/`, and the six pictures it uses from `animations/` (the drummer, `wanseo2.png`, shrunk
to 600 px wide as `build-single-file.ps1` does). After changing the game, copy those files across again.

The page belongs to one band only (`OnlyForBand: "rumkicks"` in `SiteMap`): no other band gets its page row, menu link or
admin row, and `/game` is a 404 for them. It has no entries and no translations (`Translatable: false`), and its admin page is
Admin → Pages → Game → Edit (`AdminPage`), where it is switched on or off and leaderboard lines are deleted.

The page fits the screen exactly and never scrolls (`ViewData["FitScreen"]` in the layout, `body.page-fit` in site.css): the
stage is the biggest 16:9 that fits in the space between the menu bar and the footer (full width, or full height and centred),
measured by the browser with a CSS size container, so it follows the window as it is resized. The heading is for screen readers
only. It never shows the site's background picture or video (`NoBackground`), just the plain dark colour, since the stage
doesn't fill the screen.

**Leaderboard.** The canvas's `data-` attributes give the game three addresses on the page: `?handler=Board` (the top 5),
`?handler=Ticket` (fetched as each round starts) and `?handler=Score` (a top-5 score and name, posted with the page's antiforgery
token). The game runs in the browser, so scores can't be proved genuine; to keep casual cheating out, a score needs a signed,
single-use round ticket from at least 45 seconds earlier and at most 30 minutes old, must be between -9999 and 9999, and posts are rate-limited
(10 per 10 minutes per IP). Names are cleaned on the server (up to 10 letters in any language, digits, single spaces, `-'.!?_&`).
Only scores that make the top 5 are stored, and the best 20 are kept, so deleting a name lets the next one move up.

## Mailing list (Subscribe page)

The Subscribe page (`/subscribe`, in the menu, can be switched off like any other page) lets visitors tick the pages they
want to hear about and give their email address. The choices are every switched-on page that has entries, except Home and Contact (Live Shows counts
once, for all gigs), with titles in the visitor's language; the page's own entries are an introduction above the form.
Subscribers are stored per band with the language they signed up in, and are listed in Admin → Mailing list, where they
can be removed. **Sending emails is a later phase.** Until then no address is confirmed: the first email to each person should
ask them to confirm (double opt-in), and every email will need an unsubscribe link.

Sign-up for an address already on the list adds the newly ticked pages and never removes any, and the thank-you message is
the same either way, so the form can't be used to change or discover someone else's subscription. Posts are rate-limited
(5 per 10 minutes per IP, page views aren't limited), and a hidden spam-trap field quietly drops bot posts. The form's labels
are in English for now; translating fixed text like this is a later item.

## Page editor status (December 2026)

Done: entries made of rows of 1–3 text/picture/gallery items in five layouts, text formatting (preset colours, default font per band
and page), picture upload with resizing, galleries with a full-photo viewer, per-language text with auto-translation, manual or
date ordering, expiry dates (Upcoming/Past for gigs), the entries grid, and the new News page.

Next phases: page-specific features (contact form), embeds (Spotify; YouTube is done as video grids),
unused-picture clean-up, password change/reset, optional 2FA. Mailing list: sending emails
(confirmation, notifications of new entries, unsubscribe link), and translating the Subscribe form's labels.
