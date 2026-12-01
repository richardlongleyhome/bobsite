# BobSite – Requirements

Source: original project outline (`bobsite.txt`, December 2026). This document restates those requirements
for reference, records how each one was interpreted, and tracks its status across the phased build.

Status key: **Done** · **Partial** · **Planned** (later phase)

---

## 1. Overview

A website for a band, built so that other bands can use the same site and database while visitors see
each band's site as entirely separate.

| # | Requirement | Status | Notes |
|---|---|---|---|
| 1.1 | One site and database serve multiple bands | Done | One app and one database; each band is a row in `Bands`. |
| 1.2 | Each band appears to visitors as an entirely separate site | Done | Band is chosen from the request's host name. Nothing from other bands is shown or linked. |
| 1.3 | The URL is the band's own domain (e.g. `rumkicks.com`), not `bobsite.com/rumkicks` | Done | Domains are stored in `BandDomains`. `www.` is matched automatically. The project itself is called BobSite. |
| 1.4 | All database tables, where relevant, have a `BandId` identifying which band each row belongs to | Done | Band-specific tables implement `IBandScoped`. Queries are automatically filtered to the current band, and `BandId` is set on insert. |

## 2. Layout and appearance

| # | Requirement | Status | Notes |
|---|---|---|---|
| 2.1 | Responsive: works on PC, tablet and phone | Done | |
| 2.2 | Layout is optimal on each type of device, not a compromise | Done | Desktop/tablet: inline menu bar with dropdowns. Phone: full-height slide-in menu with every page listed (no nested taps). |
| 2.3 | Background is a darkened image | Done | A dark overlay is applied automatically over the band's image. |
| 2.4 | Landscape background image for desktop/tablet, portrait image for phone | Done (images pending) | Chosen by screen orientation. Paths are set per band in Admin → Settings. **Images to be supplied by the owner.** Until then a dark gradient is shown. |

## 3. Pages and menu

The site has several pages, selected from a menu:

| Page | Sub-pages | Status |
|---|---|---|
| Home | | Framework done |
| Live shows | Upcoming, Past | Framework done |
| Music | | Framework done |
| History | | Framework done |
| Gallery | | Framework done |
| Shop | Music, Merch | Done (see 3.2) |
| Social Media | | Framework done |
| Contact | | Framework done |

"Framework done" means: the page exists, appears in the menu, can be switched on or off, and has editable
translatable content (title plus body). The page-specific functionality is added in later phases.

| # | Requirement | Status | Notes |
|---|---|---|---|
| 3.1 | Pages selected from a menu | Done | Menu labels come from each page's title, translated. |
| 3.2 | Shop pages simply link to Bandcamp pages for now, each opening in a new browser tab | Done | Admin → Shop links. Only `https://` URLs are accepted. Links open with `target="_blank" rel="noopener noreferrer"`. |
| 3.3 | Page-specific functionality for each page | Planned | E.g. gig listings, music players, gallery uploads, contact form, social links. |

## 4. Languages and translation

| # | Requirement | Status | Notes |
|---|---|---|---|
| 4.1 | Site language selection | Done | Language menu in the header. Initial choice follows the visitor's browser language, then the band's default. The choice is remembered in a cookie. |
| 4.2 | The site allows translations | Done | Each band chooses its languages (Admin → Settings). |
| 4.3 | When page content is edited or added, a button performs automatic translation | Done | "Auto-translate to all languages", plus one button per language. Translates from the band's default language. Provider: Azure AI Translator (configurable). |
| 4.4 | Manual edits to translations are possible | Done | Each language has its own editor. Hand-edited text is marked *edited*, machine text *auto*, and text whose source changed since is *outdated*. |
| 4.5 | All translated text is stored in the database | Done | `PageContents` (one row per band, page and language) and `ShopLinkTranslations`. |

## 5. Admin

| # | Requirement | Status | Notes |
|---|---|---|---|
| 5.1 | Hidden admin page, reached via a direct URL | Done | Not linked from the public site. Path is configurable (`Admin:Path`, default `/admin`; change it before going live). Sends `noindex`. |
| 5.2 | Admin requires login | Done | |
| 5.3 | Admin has pages for editing each of the public pages | Done (framework) | One editor covers every page's title and body. Page-specific editors are added alongside each page's functionality. |
| 5.4 | Admin can turn each page on or off | Done | Home is always on. Turning a menu group off hides its sub-pages; a group with no visible sub-pages is hidden. |

## 6. Security

| # | Requirement | Status | Notes |
|---|---|---|---|
| 6.1 | All admin input is protected against XSS | Done | Rich content is sanitised on save with an allow-list (also applied to machine translations). Other output is HTML-encoded. A strict Content-Security-Policy blocks inline scripts. URLs are validated. |
| 6.2 | Login uses secure methods | Done | ASP.NET Core Identity (hashed passwords, 12+ characters), lockout after 5 failures, rate limiting, HttpOnly/SameSite=Strict/Secure cookies, antiforgery tokens. Users can only sign in on their own band's domain. |
| 6.3 | No obvious option to register | Done | No sign-up link anywhere. The registration page returns "not found" without a valid code. |
| 6.4 | Registration is via a link to a hidden registration page | Done | Created in Admin → Users & invites, or with the `create-invite` server command. |
| 6.5 | The link contains a code that must match a value stored securely in the database, unique to the person registering | Done | Each code is 256 random bits, single-use, expiring, and optionally tied to one email address. **Interpretation:** the database stores a one-way SHA-256 hash rather than reversible encryption. This meets the intent more strongly: a database leak cannot reveal usable links. |

## 7. Delivery

| # | Requirement | Status | Notes |
|---|---|---|---|
| 7.1 | Phased build | In progress | **Phase 1 (basic framework, everything above): done, December 2026.** |
| 7.2 | Page functionality added in later phases | Planned | |
| 7.3 | Background images supplied later by the owner | Pending | |

---

## Decisions made during Phase 1

These weren't specified in the outline. Each can be revisited.

- **Technology:** ASP.NET Core Razor Pages (.NET 10), EF Core with SQL Server, ASP.NET Core Identity.
- **Translation provider:** Azure AI Translator (free tier: 2 million characters a month), behind an interface so it can be swapped (e.g. DeepL).
- **Each admin user belongs to one band.** Managing two bands needs two accounts, with different email addresses.
- **Bands and domains are created on the server** (`add-band` command), not in the admin, because domains also need DNS changes.
- **Content is edited as HTML** in Phase 1. A WYSIWYG editor is planned.

## Candidate items for later phases

- Page functionality: gigs (upcoming/past), music (players/embeds), history, gallery (uploads), social links, contact form
- WYSIWYG content editor
- Background image upload in admin
- Password change and reset; optional two-factor authentication
- Menu reordering in admin
- Admin UI in languages other than English
