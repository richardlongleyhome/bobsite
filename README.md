# BobSite

Multi-band website. One app and one database serve many bands; each band is reached on its own
domain (e.g. `rumkicks.com`) and looks to visitors like an entirely separate site.

ASP.NET Core Razor Pages (.NET 10), EF Core + SQL Server, ASP.NET Core Identity.

Requirements and their status: [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md).

## Running locally

```
dotnet run --launch-profile https
```

On first run in Development the app creates the database, seeds a **Demo Band** on `localhost`
(languages en/de/fr), and prints a one-time admin registration link to the console:

```
No admin user yet for the demo band. Register at: /admin/account/register?code=...
```

Open that path on the site to create your admin account. Admin is at `/admin`.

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

**Adding a page in a later phase:** add it to `SiteMap.All`, create the Razor page deriving from `BandPageModel`.
It's provisioned for every band at startup and appears in the admin automatically.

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
- **XSS:** rich content is sanitised on save with an allow-list (HtmlSanitizer), including machine-translation output. Everything else is HTML-encoded by Razor. A strict Content-Security-Policy blocks inline scripts and styles. Loosen it in `Infrastructure/Security.cs` when adding embeds (YouTube, Spotify, etc.).
- Data-protection keys are stored in the database, so sign-ins survive restarts and work across servers.

## Phase 1 status

Done: multi-band framework, responsive layout with landscape/portrait backgrounds, menu, all pages with
on/off switches, per-language content editing with auto-translation, shop links (open in a new tab),
language selector, secure admin login, invite-only registration, users and invites admin.

Next phases: page-specific features (gig listings, music players, gallery uploads, contact form, social links),
a WYSIWYG editor, background image upload, password change/reset, optional 2FA.
