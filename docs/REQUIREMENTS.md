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
| 2.3 | Background is a darkened image | Done | A black layer always covers the band's picture. Its darkness is set per band (50–90%, default 70%) in Admin → Settings. |
| 2.4 | Landscape background image for desktop/tablet, portrait image for phone | Done | Uploaded per band in Admin → Settings → Background. *5 Dec 2026:* one picture for all screens for now (Rumkicks: a live photo); an optional phone picture replaces it on screens taller than they are wide. "Keep in view" (top / middle / bottom) chooses which part of a tall picture stays visible on wide screens (Rumkicks: top, for the face). Until a picture is set, a dark gradient is shown. |

## 3. Pages and menu

The site has several pages, selected from a menu:

| Page | Sub-pages | Status |
|---|---|---|
| Home | | Page editor done |
| News *(added with the page editor)* | | Page editor done |
| Live shows | Upcoming, Past | Page editor done (gigs split by expiry date) |
| Music | | Page editor done |
| History | | Page editor done |
| Gallery | | Page editor done, with galleries *(requested 6 Dec 2026)*: a grid of thumbnails opening full photos with previous/next arrows. Any page can use them, in a one-item row (with an optional left/centre/right heading) or the 2/3 part of a two-item row. |
| Shop | (Music and Merch tiles) | Done (see 3.2). *7 Dec 2026:* one page with a tile per category, no longer two sub-pages, and no intro entries |
| Contact | | Page editor done |

"Page editor done" means: the page exists, appears in the menu, can be switched on or off, has a translatable
title, and its body is built from entries with the page editor (section 8). Page-specific functionality beyond
that (e.g. a contact form) is added in later phases.

| # | Requirement | Status | Notes |
|---|---|---|---|
| 3.1 | Pages selected from a menu | Done | Menu labels come from each page's title, translated. |
| 3.2 | Shop pages simply link to Bandcamp pages for now, each opening in a new browser tab | Done | Admin → Pages → Shop (in its tiles; until 7 Dec 2026 a separate Admin → Shop links page). Only `https://` URLs are accepted. Links open with `target="_blank" rel="noopener noreferrer"`. |
| 3.3 | Page-specific functionality for each page | Planned | E.g. gig listings, music players, gallery uploads, contact form. |
| 3.4 | Social media icons linking to the band's Instagram, YouTube, Spotify, Facebook and Twitter pages, replacing the Social Media page *(requested 4 Dec 2026)* | Done | No Social Media page: icons are always visible in a footer pinned to the bottom of the screen on every page. Admin → Social media has a "Show" tick box and an address per platform; a ticked icon with no address links to the home page. Addresses must be https and on that platform's own domain, and open in a new tab. Twitter is shown as "X (Twitter)" with the X logo and accepts x.com or twitter.com addresses. The old Social Media page and its content are removed by the SocialIcons migration. |

## 4. Languages and translation

| # | Requirement | Status | Notes |
|---|---|---|---|
| 4.1 | Site language selection | Done | Language menu in the header. Initial choice follows the visitor's browser language, then the band's default. The choice is remembered in a cookie. |
| 4.2 | The site allows translations | Done | Each band chooses its languages in Admin → Settings: add any language, hide one (translations kept), remove one (translations deleted, with confirmation), or change the default (source) language. Page names (menu labels and headings) are translated like all other content. |
| 4.3 | When page content is edited or added, a button performs automatic translation | Done | "Auto-translate to all languages", plus one button per language. Translates from the band's default language. Provider: Azure AI Translator (configurable). |
| 4.4 | Manual edits to translations are possible | Done | Each language has its own editor. Hand-edited text is marked *edited*, machine text *auto*, and text whose source changed since is *outdated*. |
| 4.5 | All translated text is stored in the database | Done | `PageContents` (one row per band, page and language) and `ShopLinkTranslations`. |

## 5. Admin

| # | Requirement | Status | Notes |
|---|---|---|---|
| 5.1 | Hidden admin page, reached via a direct URL | Done | Hidden from visitors: only this band's signed-in admins see an "Admin" link in the site menu (changed 4 Dec 2026); pages showing it are never cached. Anyone else who types the address is sent to sign in. Path is configurable (`Admin:Path`, default `/admin`; change it before going live). Sends `noindex`. |
| 5.2 | Admin requires login | Done | |
| 5.3 | Admin has pages for editing each of the public pages | Done (framework) | One editor covers every page's title and body. Page-specific editors are added alongside each page's functionality. |
| 5.4 | Admin can turn each page on or off | Done | Home is always on. *7 Dec 2026:* so are Live Shows' Upcoming and Past halves; Live Shows as a whole can still be switched off. Turning a menu group off hides its sub-pages; a group with no visible sub-pages is hidden. |
| 5.5 | The admin looks tidier, without the full site styling *(requested 6 Dec 2026)* | Done | The band's background picture shows faintly behind a mostly white layer. Messages, "are you sure?" questions and the link box are the admin's own styled boxes instead of the browser's plain pop-ups (only the browser's "leave site?" warning can't be styled). |
| 5.6 | A logo on the home page in place of the title, uploaded on the Home page's edit screen *(requested 7 Dec 2026)* | Done | Stored exactly as uploaded (not resized in the browser), so a PNG keeps its transparent background. The title stays as the picture's text for screen readers and search engines, and is still the menu label. Replace or remove from the same screen. |
| 5.7 | After saving an entry, a brief message that clears itself, then back to the page's list of entries *(requested 7 Dec 2026)* | Done | The editor dims while "Entry added/saved" shows (about 2 s, or until closed), then opens the list at the top with the entry briefly highlighted where it is (no scrolling). "Save and translate" stays in the editor to review the translation; errors stay as banners. All other "saved" messages in the admin are also pop-ups that fade. |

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
| 7.1 | Phased build | In progress | **Phase 1 (basic framework): done, 1 December 2026.** **Page editor (section 8): done, 4 December 2026.** |
| 7.2 | Page functionality added in later phases | Planned | |
| 7.3 | Background images supplied later by the owner | In progress | First picture supplied 5 Dec 2026, for Rumkicks. |

## 8. Page editor

Added to the outline in December 2026 under the heading "Page Editor".

| # | Requirement | Status | Notes |
|---|---|---|---|
| 8.1 | All pages are built with the same editor | Done | Every page except the Upcoming/Past views (and, until 7 Dec 2026, the Shop menu group: now one page, 8.21). Gigs are edited once, under Live Shows. *7 Dec 2026:* Live Shows is one admin page: Upcoming and Past have no page or row of their own, and their titles (the toggle's button labels) are edited there under "Toggle labels". |
| 8.2 | A page is a series of entries; an entry is a table of information (text, pictures, links...) | Done | Stored as `PageEntries` (layout as JSON) and `PageEntryTexts` (text per language). |
| 8.3 | An entry has one or more rows | Done | Up to 50 rows. |
| 8.4 | A row has 1, 2 or 3 items | Done | Items are text, a picture or a gallery (8.18); an item can also be left empty. |
| 8.5 | Two-item rows: equal halves, 1/3 + 2/3, or 2/3 + 1/3 | Done | Five row formats in all. On phones a row's items stack. |
| 8.6 | A new entry starts as one row with a single item | Done | The item offers "Text", "Picture" or (where allowed, 8.18) "Gallery". |
| 8.7 | A selected row has a (preferably graphical) choice of the five formats | Done | Click a row to select it; the format menu shows a diagram of each layout. Shrinking a row asks before removing items that have content. *6 Dec 2026:* one row is edited at a time; the others are dimmed and slightly smaller, and the formatting toolbar sits inside the selected row and stays in view while scrolling. |
| 8.8 | Add, remove (with confirmation), move up and move down a row | Done | |
| 8.9 | Text: choose the font, size and colour | Done | Applied to selected text, along with bold/italic/underline, alignment, lists and links. **Interpretation:** fonts are a fixed list of common system fonts (8) and sizes a fixed list (6, relative so they scale on phones); this list is also the security allow-list. *6 Dec 2026:* colour is 18 preset colours, "Default colour", or any colour from the browser's picker. The font list starts on the default font (8.19) and shows the font where the cursor is. |
| 8.10 | Pictures can be resized if too large; the resized copy is stored on the site without changing the user's original | Done | Resizing happens in the browser before upload (default max 1600 px wide, presets and a slider). Pictures already in an entry can be resized again. Redrawing strips camera data such as GPS location. Animated GIFs kept at full size are uploaded unchanged. Optional description (alt text) and link per picture. |
| 8.11 | The editor works on phones | Done | Stacked items, wrapping toolbar, full-screen resize dialog. |
| 8.12 | Pages can sort entries by date (posted or expiry, ascending or descending), or manually | Done | Chosen per page (Admin → page → "Order entries by"). Defaults: News, posted date newest first; others manual. Live Shows has fixed orders (8.15). |
| 8.13 | Dated entries have a posted date (default today) and an optional expiry date | Done | Shown in the editor when the page is sorted by date. Expired entries are hidden. Gigs instead have a single required "Gig date". |
| 8.14 | News: sorted by date added, newest first | Done | The posted date is shown on each entry. |
| 8.15 | Live Shows: gigs appear under Upcoming or Past depending on whether they have expired | Done | *Revised 4 Dec 2026:* one list of gigs, shown on one Live Shows page with an Upcoming / Past toggle (a single menu link). Upcoming: soonest first. Past: most recent first. A gig moves to Past automatically once its date has gone (a gig today is still upcoming). The gig date is required. The admin grid lists gigs the same way, in Upcoming and Past groups. |
| 8.16 | History: ascending dates, or no dates and manual order | Done | Via the sort setting. |
| 8.17 | Manual order: new entries go at the end; a grid of minimised entries allows moving and deleting | Done | The grid shows a thumbnail, the start of the text, dates and translation status. Move arrows appear in manual order; delete asks for confirmation. |
| 8.18 | Galleries: a set of photos in one item, shown as a grid of thumbnails; clicking one shows the full photo with previous/next arrow buttons *(requested 6 Dec 2026)* | Done | Any page can use them (the Gallery page works this way). Only in a one-item row, or the 2/3 part of a two-item row; the layout menu blocks layouts with no room. In a one-item row an optional heading, aligned left, centre or right and translated like text; with the cursor in it, the toolbar's font, size and colour apply to the whole heading. Photos are resized in the browser (at most 1600 px, plus a 400 px thumbnail), with descriptions and reordering; up to 200 per gallery. The viewer also works with the keyboard arrows and by swiping. |
| 8.19 | A default font, set in Settings and optionally per page, which the font lists start on *(requested 6 Dec 2026)* | Done | Admin → Settings → Default font for the band; each page with entries can override it. Applies to entry text with no font of its own (not titles or the menu). "Standard" means the site's own font. |
| 8.20 | Music: a grid of YouTube video thumbnails in one permanent entry, three across on a computer, with an optional heading; videos can be added, removed and reordered at any time, and play on the page *(requested 7 Dec 2026)* | Done | Built as a "Videos" item that any page can use (same room rules and heading as galleries, 8.18). The Music page has exactly one entry: its admin screen has an "Edit videos" button and no adding, sorting or deleting entries. A video is added by pasting its YouTube link; its title is filled in from YouTube (editable, the same in every language), and videos that are private, deleted or not allowed on other sites are refused with a reason. Two across on tablets, one on phones. Clicking a thumbnail swaps in YouTube's privacy-enhanced player (youtube-nocookie.com, loaded only when clicked); starting another video stops the first. Without JavaScript the thumbnail opens the video on YouTube. |
| 8.21 | Shop: Music and Merch combined into one Shop page, as two tiles *(requested 7 Dec 2026)* | Done | One menu link (no dropdown). The page shows a Music tile and a Merch tile side by side (stacked on phones), each listing its links; a tile with no links is left out. Admin → Pages → Shop shows the same tiles, each with its links (reorder, edit, delete) and an "Add a link" box; the separate Shop links admin page was folded into it, and Shop has no entries of its own. The tiles' headings are the old sub-pages' titles, edited (and translated) on the Shop page under "Tile headings"; the sub-pages have no page or row of their own any more, and old admin links to them open Shop. On the Subscribe page Shop is one choice. |

**Translation of entries:** rows and pictures are shared by all languages; only text is translated, item by item.
Visitors see each text item in their language, falling back to the default language for items not yet translated.
Status per entry and language: source / edited / auto / outdated / missing.

**Security:** entry text is sanitised on save (including machine translations). Inline styles are limited to colour,
the listed fonts and sizes, and alignment; the Content-Security-Policy allows inline style attributes for this, while
still blocking inline scripts and `<style>` elements. Uploads are checked by content (JPEG, PNG, WebP, GIF only, 15 MB max),
given random names, stored outside the web root, and only served on the owning band's domain.

**Existing content:** the Phase 1 body text of each page was moved into a first entry by the database migration
(the "Content coming soon." placeholder was dropped).

## 9. Admin access and mailing list

Added 5 December 2026, replacing the earlier idea of how the admin is reached.

| # | Requirement | Status | Notes |
|---|---|---|---|
| 9.1 | A signed-in admin sees an Admin link in the site menu, to move easily between the site and the admin | Done | Admin's "View site" now opens in the same tab. |
| 9.2 | Otherwise the admin page is reached only by a link the owner supplies; opening it signed out asks the person to sign in | Done | Returns them to the page they asked for after signing in. |
| 9.3 | Only admins sign in; nobody else needs an account | Done | |
| 9.4 | A Subscribe page where visitors choose which pages' additions they want to hear about and give their email address | Done | Choices: every switched-on page with entries except Home and Contact (Live Shows once). Listed in Admin → Mailing list, with removal. *8 Dec 2026:* the form's wording (the line above the choices, the email label, the button, the note under it, the thank-you message and the error messages) is edited and translated in Admin → Pages → Subscribe under "Form wording", like page titles; a box left empty shows the default language's wording, or the built-in English. |
| 9.5 | How the mailing list sends emails | Planned | Must include confirming the address first and an unsubscribe link in every email. |

## 10. Game page

Added 12 December 2026.

| # | Requirement | Status | Notes |
|---|---|---|---|
| 10.1 | A Game page for Rumkicks only, headed "Game", as the last menu item before the language selector | Done | The "Don't Touch My Head" browser game (built separately in `repos/game`), served from `wwwroot/games/yeawon/`. Pages can now belong to one band (`OnlyForBand` in the site map): other bands never get the page, its menu link or its admin row. Not on the Subscribe page. |
| 10.2 | The game itself unchanged, apart from a top-5 leaderboard with names, shown on the opening screen and when the game ends | Done | A top-5 score asks for the player's name (up to 10 letters, any language) before the end screen, which then shows it on the board. Scores are shared through the site; opened on its own (index.html), the game keeps the top 5 in that browser. |
| 10.3 | Admin: no content or translations; switch the page off, and delete leaderboard entries (e.g. an offensive name) | Done | Admin → Pages → Game → Edit. Deleting a line lets the next best score move up (the 20 best are kept). |
| 10.4 | The game is as big as possible, always fully within the menu bar and the footer, with no scrolling and no visible heading *(requested 12 Dec 2026)* | Done | The page never scrolls; the stage is the biggest 16:9 that fits between the menu bar and the footer (full width, or full height and centred) and resizes with the window. The "Game" heading is kept for screen readers only. |
| 10.5 | No background picture or video on the Game page *(requested 12 Dec 2026)* | Done | The stage doesn't fill the screen, so the page shows the plain dark colour instead (`NoBackground` in the site map). |

---

## Decisions made during Phase 1

These weren't specified in the outline. Each can be revisited.

- **Technology:** ASP.NET Core Razor Pages (.NET 10), EF Core with SQL Server, ASP.NET Core Identity.
- **Translation provider:** Azure AI Translator (free tier: 2 million characters a month), behind an interface so it can be swapped (e.g. DeepL).
- **Each admin user belongs to one band.** Managing two bands needs two accounts, with different email addresses.
- **Bands and domains are created on the server** (`add-band` command), not in the admin, because domains also need DNS changes.
- **Content is edited as HTML** in Phase 1. Replaced by the page editor (section 8).
- **Development band and auto-login (temporary, December 2026):** in Development the site runs as the one band "Rumkicks" on localhost (English and Korean), with an admin account signed in automatically, so account security can be tested later. Development environment only; switched off with `DevSite:AutoLogin`.

## Candidate items for later phases

- Page functionality: music (players/embeds), contact form
- Embeds in entries (YouTube, Spotify, Bandcamp players)
- Clean-up of pictures no longer used by any entry; a picture library to reuse uploads
- Web fonts (would need adding to the site, as the security policy only allows local fonts)
- Password change and reset; optional two-factor authentication
- Menu reordering in admin
- Admin UI in languages other than English
