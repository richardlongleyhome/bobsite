// BobSite page editor: edits one entry (rows of 1-3 items holding text or a picture).
// The layout is edited in the default language; other languages share it and only their text is edited.
// The whole entry is posted back as JSON in the form's EditorJson field; the server validates and sanitises it.
// No inline scripts or handlers (the Content-Security-Policy blocks them): everything is wired up here.
(function () {
    'use strict';

    const dataEl = document.getElementById('entry-editor-data');
    const root = document.getElementById('entry-editor');
    const form = document.getElementById('entry-form');
    if (!dataEl || !root || !form) return;

    const data = JSON.parse(dataEl.textContent);
    const FORMATS = [
        { id: 'one', count: 1, label: 'One item' },
        { id: 'halves', count: 2, label: 'Two items, equal widths' },
        { id: 'thirdTwoThirds', count: 2, label: 'Two items: 1/3 left, 2/3 right' },
        { id: 'twoThirdsThird', count: 2, label: 'Two items: 2/3 left, 1/3 right' },
        { id: 'thirds', count: 3, label: 'Three items, equal widths' },
    ];
    const CSS_NAME = { one: 'one', halves: 'halves', thirdTwoThirds: 'third-twothirds', twoThirdsThird: 'twothirds-third', thirds: 'thirds' };
    const MARKER = 'bobsite-format-marker';
    // Galleries and video grids take room: only a one-item row, or the 2/3 part of a two-item row (same rule as EntryJson.GalleryAllowed).
    const GALLERY_SLOT = { one: 0, thirdTwoThirds: 1, twoThirdsThird: 0 };
    const galleryAllowed = (format, index) => GALLERY_SLOT[format] === index;
    const isWide = item => item.type === 'gallery' || item.type === 'videos';
    const MAX_PHOTOS = 200;
    const MAX_VIDEOS = 100;
    const PHOTO_MAX_EDGE = 1600; // full photo: longest side
    const THUMB_MIN_EDGE = 400;  // thumbnail: shortest side (the grid crops it square)
    // Preset text colours, chosen to read well on the site's dark panels. "More colours…" allows any colour.
    const COLOURS = [
        ['#ffffff', 'White'], ['#cfcfcf', 'Light grey'], ['#8a8a8a', 'Grey'], ['#444444', 'Dark grey'], ['#000000', 'Black'], ['#8b5a2b', 'Brown'],
        ['#e53935', 'Red'], ['#9b1c1c', 'Dark red'], ['#ff8c1a', 'Orange'], ['#e8b04a', 'Gold'], ['#ffd93b', 'Yellow'], ['#b5e550', 'Lime'],
        ['#3cb44b', 'Green'], ['#1fb5a8', 'Teal'], ['#6ec6ff', 'Sky blue'], ['#2f7de1', 'Blue'], ['#9c4dcc', 'Purple'], ['#ff6fae', 'Pink'],
    ];

    const state = {
        layout: data.layout && Array.isArray(data.layout.rows) ? data.layout : { rows: [] },
        texts: data.texts || {},
        lang: data.lang || data.source,
        selectedRow: null,
        lastColour: '#e8b04a',
        dirty: false,
    };
    data.cultures.forEach(c => { if (!state.texts[c.code]) state.texts[c.code] = {}; });
    if (state.layout.rows.length === 0) state.layout.rows.push(newRow());
    state.selectedRow = state.layout.rows[0].id;

    const isSource = () => state.lang === data.source;
    const findRow = id => state.layout.rows.find(r => r.id === id);
    const findItem = id => { for (const r of state.layout.rows) { const i = r.items.find(x => x.id === id); if (i) return i; } return null; };
    const formatOf = id => FORMATS.find(f => f.id === id) || FORMATS[0];
    const token = () => (form.querySelector('input[name="__RequestVerificationToken"]') || {}).value || '';

    function markDirty() { state.dirty = true; }

    // ---- ids ---------------------------------------------------------------
    function allIds() {
        const ids = new Set();
        state.layout.rows.forEach(r => { ids.add(r.id); r.items.forEach(i => ids.add(i.id)); });
        return ids;
    }
    function newId(prefix) {
        const ids = allIds();
        let id;
        do { id = prefix + Math.random().toString(36).slice(2, 10); } while (ids.has(id));
        return id;
    }
    function newItem() { return { id: newId('i'), type: 'empty' }; }
    function newRow() { return { id: newId('r'), format: 'one', items: [newItem()] }; }

    function itemHasContent(item) {
        if (item.type === 'image') return true;
        if (item.type === 'gallery') return (item.photos || []).length > 0 || data.cultures.some(c => (state.texts[c.code][item.id] || '').trim() !== '');
        if (item.type === 'videos') return (item.videos || []).length > 0 || data.cultures.some(c => (state.texts[c.code][item.id] || '').trim() !== '');
        if (item.type !== 'text') return false;
        return data.cultures.some(c => textIsNonEmpty(state.texts[c.code][item.id]));
    }
    // Galleries and video grids in one-item rows have a heading, stored per language like text.
    const hasHeading = (row, item) => isWide(item) && row.format === 'one';
    function textIsNonEmpty(html) {
        if (!html) return false;
        const div = document.createElement('div');
        div.innerHTML = html;
        return div.textContent.trim().length > 0 || div.querySelector('img') !== null;
    }
    function dropTexts(itemIds) {
        data.cultures.forEach(c => itemIds.forEach(id => { delete state.texts[c.code][id]; }));
    }

    // ---- small DOM helper --------------------------------------------------
    function el(tag, attrs, ...children) {
        const e = document.createElement(tag);
        if (attrs) for (const [k, v] of Object.entries(attrs)) {
            if (v === null || v === undefined || v === false) continue;
            if (k === 'class') e.className = v;
            else if (k === 'text') e.textContent = v;
            else if (k === 'html') e.innerHTML = v;
            else e.setAttribute(k, v === true ? '' : v);
        }
        children.flat().forEach(c => { if (c !== null && c !== undefined && c !== false) e.append(c.nodeType ? c : document.createTextNode(c)); });
        return e;
    }
    function formatDiagram(id) {
        const f = formatOf(id);
        return el('span', { class: 'ee-fmt ee-fmt-' + CSS_NAME[f.id], 'aria-hidden': 'true' }, ...Array.from({ length: f.count }, () => el('i')));
    }

    // ---- rendering -----------------------------------------------------------
    function render() {
        const scrollY = window.scrollY;
        root.replaceChildren(renderTabs(), renderRows(), renderFooter());
        // One row is edited at a time: the formatting toolbar sits in that row.
        if (!findRow(state.selectedRow)) state.selectedRow = state.layout.rows[0].id;
        placeToolbar(renderToolbar());
        window.scrollTo(0, scrollY);
        document.getElementById('editor-lang').value = state.lang;
    }

    function renderTabs() {
        if (data.cultures.length < 2) return document.createComment('one language');
        const ul = el('ul', { class: 'nav nav-tabs ee-tabs', role: 'tablist' });
        data.cultures.forEach(c => {
            const active = c.code === state.lang;
            const badge = c.code === data.source ? el('span', { class: 'badge text-bg-primary', text: 'source' })
                : c.state ? el('span', { class: 'badge ' + badgeClass(c.state), text: c.state }) : null;
            ul.append(el('li', { class: 'nav-item', role: 'presentation' },
                el('button', { type: 'button', class: 'nav-link' + (active ? ' active' : ''), role: 'tab', 'aria-selected': active ? 'true' : 'false', 'data-act': 'lang', 'data-lang': c.code },
                    c.name, ' ', badge)));
        });
        return ul;
    }
    function badgeClass(label) {
        return { edited: 'text-bg-success', auto: 'text-bg-info', outdated: 'text-bg-warning', missing: 'text-bg-light border' }[label] || 'text-bg-light border';
    }

    function renderToolbar() {
        const bar = el('div', { class: 'ee-toolbar', role: 'toolbar', 'aria-label': 'Text formatting' });

        // Shows the font where the cursor is. "-" is the page's default font (the text has no font of its own).
        const font = el('select', { class: 'form-select form-select-sm', 'data-cmd': 'font', 'aria-label': 'Font', title: 'Font' },
            el('option', { value: '-', text: data.defaultFontName + ' (default)' }),
            ...data.fonts.filter(f => f.stack !== data.defaultFont).map(f => el('option', { value: f.stack, text: f.name })));
        const size = el('select', { class: 'form-select form-select-sm', 'data-cmd': 'size', 'aria-label': 'Text size', title: 'Text size' },
            el('option', { value: '', text: 'Size…' }),
            ...data.sizes.map(s => el('option', { value: s.value, text: s.name })));
        const swatches = el('div', { class: 'ee-swatches' }, ...COLOURS.map(([value, name]) => {
            const b = el('button', { type: 'button', class: 'ee-swatch', 'data-color': value, title: name, 'aria-label': name });
            b.style.backgroundColor = value;
            return b;
        }));
        const colourA = el('span', { class: 'ee-color-a', text: 'A' });
        colourA.style.textDecorationColor = state.lastColour;
        const color = el('div', { class: 'dropdown ee-color' },
            el('button', { type: 'button', class: 'btn btn-sm btn-light dropdown-toggle', 'data-bs-toggle': 'dropdown', 'data-bs-auto-close': 'outside', 'aria-expanded': 'false', title: 'Text colour', 'aria-label': 'Text colour' }, colourA),
            el('div', { class: 'dropdown-menu ee-color-menu' },
                swatches,
                el('button', { type: 'button', class: 'btn btn-sm btn-light w-100 mt-2', 'data-color': '', text: 'Default colour' }),
                el('label', { class: 'ee-color-custom mt-2' },
                    el('span', { text: 'More colours…' }),
                    el('input', { type: 'color', 'data-cmd': 'color', value: state.lastColour, 'aria-label': 'Choose any colour' }))));

        const btn = (cmd, label, title, extra) => el('button', { type: 'button', class: 'btn btn-sm btn-light' + (extra || ''), 'data-cmd': cmd, title, 'aria-label': title, html: label });
        bar.append(
            el('div', { class: 'ee-tb-group' }, font, size, color),
            el('div', { class: 'ee-tb-group' },
                btn('bold', '<b>B</b>', 'Bold'), btn('italic', '<i>I</i>', 'Italic'), btn('underline', '<u>U</u>', 'Underline')),
            el('div', { class: 'ee-tb-group' },
                btn('justifyLeft', '&#8676;', 'Align left'), btn('justifyCenter', '&#8596;', 'Centre'), btn('justifyRight', '&#8677;', 'Align right')),
            el('div', { class: 'ee-tb-group' },
                btn('insertUnorderedList', '&bull;&nbsp;List', 'Bulleted list'), btn('insertOrderedList', '1.&nbsp;List', 'Numbered list')),
            el('div', { class: 'ee-tb-group' },
                btn('link', 'Link', 'Add a link to the selected text'), btn('unlink', 'Unlink', 'Remove link'),
                btn('removeFormat', 'Clear', 'Clear formatting of the selected text')),
        );
        return bar;
    }

    function renderRows() {
        const wrap = el('div', { class: 'ee-rows' });
        const rows = state.layout.rows;
        rows.forEach((row, index) => wrap.append(renderRow(row, index, rows.length)));
        return wrap;
    }

    function renderRow(row, index, total) {
        const selected = row.id === state.selectedRow;
        const div = el('div', { class: 'ee-row' + (selected ? ' is-selected' : ''), 'data-row': row.id });
        if (total > 1) div.append(el('div', { class: 'ee-row-hint', text: 'Row ' + (index + 1) + ' · click to edit' }));

        if (isSource()) {
            const f = formatOf(row.format);
            // A row with a gallery or videos can only take layouts that have room for it.
            const wide = row.items.find(isWide);
            const menu = el('ul', { class: 'dropdown-menu ee-fmt-menu' },
                ...FORMATS.map(opt => {
                    const blocked = !!wide && !(opt.id in GALLERY_SLOT);
                    const label = opt.label + (blocked ? (wide.type === 'videos' ? ' (no room for videos)' : ' (no room for a gallery)') : '');
                    return el('li', null,
                        el('button', { type: 'button', class: 'dropdown-item' + (opt.id === row.format ? ' active' : ''), 'data-act': 'format', 'data-format': opt.id, title: label, 'aria-label': label, disabled: blocked },
                            formatDiagram(opt.id), el('span', { class: 'ee-fmt-label', text: label })));
                }));
            const tools = el('div', { class: 'ee-row-tools' },
                el('span', { class: 'ee-row-label', text: 'Row ' + (index + 1) + ' of ' + total }),
                el('div', { class: 'dropdown' },
                    el('button', { type: 'button', class: 'btn btn-sm btn-light dropdown-toggle', 'data-bs-toggle': 'dropdown', 'aria-expanded': 'false', title: 'Row layout: ' + f.label },
                        formatDiagram(f.id), el('span', { class: 'visually-hidden', text: 'Row layout: ' + f.label })),
                    menu),
                el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'row-up', disabled: index === 0, title: 'Move row up', 'aria-label': 'Move row up', html: '&uarr;' }),
                el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'row-down', disabled: index === total - 1, title: 'Move row down', 'aria-label': 'Move row down', html: '&darr;' }),
                el('button', { type: 'button', class: 'btn btn-sm btn-outline-danger', 'data-act': 'row-remove', disabled: total === 1, title: 'Remove row', text: 'Remove row' }));
            div.append(tools);
        }

        const grid = el('div', { class: 'ee-grid ee-grid-' + CSS_NAME[formatOf(row.format).id] });
        row.items.forEach((item, i) => grid.append(renderItem(item, row, i)));
        div.append(grid);
        return div;
    }

    function renderItem(item, row, index) {
        const box = el('div', { class: 'ee-item ee-item-' + item.type, 'data-item': item.id });

        if (item.type === 'empty') {
            if (isSource()) {
                box.append(el('div', { class: 'ee-empty-choice' },
                    el('span', { class: 'text-secondary small', text: 'Add:' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-outline-primary', 'data-act': 'make-text', text: 'Text' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-outline-primary', 'data-act': 'make-image', text: 'Picture' }),
                    galleryAllowed(row.format, index)
                        ? el('button', { type: 'button', class: 'btn btn-sm btn-outline-primary', 'data-act': 'make-gallery', text: 'Gallery', title: 'A grid of photos that visitors can click to see full size' })
                        : null,
                    galleryAllowed(row.format, index)
                        ? el('button', { type: 'button', class: 'btn btn-sm btn-outline-primary', 'data-act': 'make-videos', text: 'Videos', title: 'A grid of YouTube videos that visitors can play on the page' })
                        : null));
            } else {
                box.append(el('span', { class: 'text-secondary small', text: '(empty)' }));
            }
            return box;
        }

        if (item.type === 'text') {
            const html = state.texts[state.lang][item.id] || '';
            const area = el('div', {
                class: 'ee-text entry-text', contenteditable: 'true', role: 'textbox', 'aria-multiline': 'true',
                'aria-label': 'Text', lang: state.lang, 'data-text': item.id, 'data-placeholder': isSource() ? 'Type here…' : 'Type the translation here…',
            });
            area.innerHTML = html;
            if (data.defaultFont) area.style.fontFamily = data.defaultFont; // as visitors will see it
            box.append(area);
            if (!isSource()) {
                const src = state.texts[data.source][item.id] || '';
                if (textIsNonEmpty(src)) {
                    box.append(el('details', { class: 'ee-source' },
                        el('summary', { text: 'Original (' + data.source.toUpperCase() + ')' }),
                        el('div', { class: 'entry-text', html: src })));
                }
            } else {
                box.append(el('div', { class: 'ee-item-tools' },
                    el('button', { type: 'button', class: 'btn btn-sm btn-link text-danger', 'data-act': 'item-clear', text: 'Remove text' })));
            }
            return box;
        }

        if (item.type === 'gallery') return renderGallery(item, row, box);
        if (item.type === 'videos') return renderVideos(item, row, box);

        // picture
        const img = el('img', { src: '/media/' + item.image, alt: item.alt || '', width: item.width || null, height: item.height || null });
        box.append(el('div', { class: 'ee-image' }, img));
        const info = [item.width && item.height ? item.width + ' × ' + item.height : null, item.link ? 'links to ' + item.link : null, item.alt ? null : 'no description']
            .filter(Boolean).join(' · ');
        box.append(el('div', { class: 'small text-secondary text-break', text: info }));
        if (isSource()) {
            box.append(el('div', { class: 'ee-item-tools' },
                el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'image-resize', text: 'Resize' }),
                el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'image-replace', text: 'Replace' }),
                el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'image-details', text: 'Description & link' }),
                el('button', { type: 'button', class: 'btn btn-sm btn-link text-danger', 'data-act': 'item-clear', text: 'Remove' })));
        }
        return box;
    }

    // The heading's colour, font and size apply to the whole heading (set from the toolbar while the cursor is in it).
    function styleHeadingInput(input, item) {
        input.style.color = item.headingColor || '';
        input.style.fontFamily = item.headingFont || data.defaultFont || '';
        input.style.fontSize = item.headingSize || '';
    }

    // A gallery: optional heading (one-item rows only), then a grid of thumbnails. Photos are shared by all
    // languages; on the other language tabs only the heading is translated.
    function renderGallery(item, row, box) {
        const photos = item.photos || (item.photos = []);
        renderHeading(item, row, box, 'Gallery heading');

        if (photos.length === 0) {
            box.append(el('div', { class: 'ee-gallery-empty text-secondary small', text: isSource() ? 'No photos yet. Add as many as you like; you can choose several at once.' : 'No photos yet.' }));
        } else {
            box.append(el('ol', { class: 'ee-gallery-grid list-unstyled' }, ...photos.map((p, i) => el('li', { class: 'ee-photo', 'data-photo': i },
                el('img', { src: '/media/' + p.thumb, alt: p.alt || '', title: p.alt || '' }),
                isSource() ? el('div', { class: 'ee-photo-tools' },
                    el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'photo-left', disabled: i === 0, title: 'Move earlier', 'aria-label': 'Move photo ' + (i + 1) + ' earlier', html: '&larr;' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'photo-details', title: 'Description', 'aria-label': 'Description of photo ' + (i + 1), html: '&#9998;' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'photo-right', disabled: i === photos.length - 1, title: 'Move later', 'aria-label': 'Move photo ' + (i + 1) + ' later', html: '&rarr;' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-light text-danger', 'data-act': 'photo-remove', title: 'Remove photo', 'aria-label': 'Remove photo ' + (i + 1), html: '&times;' }))
                    : null))));
        }

        const info = photos.length + ' photo' + (photos.length === 1 ? '' : 's') + (photos.some(p => !p.alt) ? ' · some have no description' : '');
        box.append(el('div', { class: 'small text-secondary', text: info }));
        if (isSource()) {
            box.append(el('div', { class: 'ee-item-tools align-items-center' },
                el('button', { type: 'button', class: 'btn btn-sm btn-outline-primary', 'data-act': 'gallery-add', disabled: photos.length >= MAX_PHOTOS || uploading.has(item.id), text: '+ Add photos' }),
                el('span', { class: 'small text-secondary', 'data-gallery-status': item.id, text: uploading.get(item.id) || '' }),
                el('button', { type: 'button', class: 'btn btn-sm btn-link text-danger ms-auto', 'data-act': 'item-clear', text: 'Remove gallery' })));
        }
        return box;
    }

    // The optional heading of a gallery or video grid in a one-item row: translated per language, aligned and styled as a whole.
    function renderHeading(item, row, box, label) {
        if (!hasHeading(row, item)) return;
        const align = item.align || 'center';
        const input = el('input', {
            type: 'text', class: 'form-control ee-gallery-heading ee-align-' + align, maxlength: 200, lang: state.lang,
            'data-heading': item.id, 'aria-label': label,
            placeholder: isSource() ? label + ' (optional)' : 'Translation of the heading',
        });
        input.value = state.texts[state.lang][item.id] || '';
        styleHeadingInput(input, item);
        const line = el('div', { class: 'ee-gallery-head' }, input);
        if (isSource()) {
            line.append(el('div', { class: 'btn-group btn-group-sm', role: 'group', 'aria-label': 'Heading alignment' },
                ...[['left', '&#8676;', 'Align heading left'], ['center', '&#8596;', 'Centre heading'], ['right', '&#8677;', 'Align heading right']].map(([value, icon, title]) =>
                    el('button', { type: 'button', class: 'btn btn-light' + (value === align ? ' active' : ''), 'data-act': 'gallery-align', 'data-align': value, title, 'aria-label': title, 'aria-pressed': value === align ? 'true' : 'false', html: icon }))));
        } else {
            const src = (state.texts[data.source][item.id] || '').trim();
            if (src) line.append(el('div', { class: 'ee-source w-100', text: 'Original (' + data.source.toUpperCase() + '): ' + src }));
        }
        box.append(line);
    }

    // A video grid: optional heading (one-item rows only), then YouTube videos in order. Videos and their titles are
    // shared by all languages; on the other language tabs only the heading is translated.
    function renderVideos(item, row, box) {
        const videos = item.videos || (item.videos = []);
        renderHeading(item, row, box, 'Video heading');

        if (videos.length === 0) {
            box.append(el('div', { class: 'ee-gallery-empty text-secondary small', text: isSource() ? 'No videos yet. Click "+ Add video" and paste a YouTube link.' : 'No videos yet.' }));
        } else {
            box.append(el('ol', { class: 'ee-video-list list-unstyled' }, ...videos.map((v, i) => el('li', { class: 'ee-video', 'data-video': i },
                el('div', { class: 'ee-video-thumb' }, el('img', { src: 'https://i.ytimg.com/vi/' + v.youTubeId + '/mqdefault.jpg', alt: '' })),
                el('div', { class: 'ee-video-title small' + (v.title ? '' : ' text-secondary'), text: (i + 1) + '. ' + (v.title || '(no title)') }),
                isSource() ? el('div', { class: 'ee-photo-tools' },
                    el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'video-left', disabled: i === 0, title: 'Move earlier', 'aria-label': 'Move video ' + (i + 1) + ' earlier', html: '&larr;' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'video-title', title: 'Title', 'aria-label': 'Title of video ' + (i + 1), html: '&#9998;' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-light', 'data-act': 'video-right', disabled: i === videos.length - 1, title: 'Move later', 'aria-label': 'Move video ' + (i + 1) + ' later', html: '&rarr;' }),
                    el('button', { type: 'button', class: 'btn btn-sm btn-light text-danger', 'data-act': 'video-remove', title: 'Remove video', 'aria-label': 'Remove video ' + (i + 1), html: '&times;' }))
                    : null))));
        }

        box.append(el('div', { class: 'small text-secondary', text: videos.length + ' video' + (videos.length === 1 ? '' : 's') }));
        if (isSource()) {
            box.append(el('div', { class: 'ee-item-tools align-items-center' },
                el('button', { type: 'button', class: 'btn btn-sm btn-outline-primary', 'data-act': 'video-add', disabled: videos.length >= MAX_VIDEOS, text: '+ Add video' }),
                el('span', { class: 'small text-secondary', 'data-video-status': item.id }),
                // On a page that is just its videos (Music), the grid stays; it can still be emptied.
                data.singleEntry ? null : el('button', { type: 'button', class: 'btn btn-sm btn-link text-danger ms-auto', 'data-act': 'item-clear', text: 'Remove videos' })));
        }
        return box;
    }

    // The 11-character video id from any usual form of YouTube link (watch?v=, youtu.be/, shorts/, embed/, live/), or a bare id.
    function youTubeId(text) {
        const valid = id => !!id && /^[A-Za-z0-9_-]{11}$/.test(id);
        if (valid(text)) return text;
        let url;
        try { url = new URL(/^https?:\/\//i.test(text) ? text : 'https://' + text); } catch { return null; }
        const host = url.hostname.toLowerCase().replace(/^(www\.|m\.|music\.)/, '');
        let id = null;
        if (host === 'youtu.be') id = url.pathname.split('/')[1];
        else if (host === 'youtube.com' || host === 'youtube-nocookie.com') {
            id = url.searchParams.get('v');
            if (!id) { const m = url.pathname.match(/^\/(?:embed|shorts|live|v)\/([^/]+)/); if (m) id = m[1]; }
        }
        return valid(id) ? id : null;
    }

    async function addVideo(item) {
        const text = await AdminUi.askText('Paste the link to a YouTube video (from its Share button, or the address bar while it plays).', '', { ok: 'Add video' });
        if (text == null || !text.trim()) return;
        const id = youTubeId(text.trim());
        if (!id) { AdminUi.notice('That doesn\'t look like a link to a YouTube video. Copy it from the video\'s Share button and try again.', 'error'); return; }
        if (item.videos.some(v => v.youTubeId === id) &&
            !await AdminUi.ask('This video is already in the grid. Add it again?', { ok: 'Add again' })) return;

        const status = root.querySelector('[data-video-status="' + item.id + '"]');
        if (status) status.textContent = 'Checking with YouTube…';
        let title = '';
        try {
            const res = await fetch(data.videoInfoUrl + '&id=' + encodeURIComponent(id), { headers: { Accept: 'application/json' } });
            const info = res.ok ? await res.json() : {};
            if (info.error) { if (status) status.textContent = ''; AdminUi.notice(info.error, 'error'); return; }
            title = info.title || '';
        } catch {
            // YouTube (or the site) couldn't be reached: add the video anyway; a title can be typed in.
        }
        item.videos.push({ youTubeId: id, title });
        markDirty(); render();
        if (!title) AdminUi.notice('Video added. YouTube didn\'t give its title; use the pencil button to type one if you like.', 'success');
    }

    function renderFooter() {
        const foot = el('div', { class: 'ee-footer' });
        if (isSource()) {
            foot.append(
                el('button', { type: 'button', class: 'btn btn-outline-primary', 'data-act': 'row-add', text: '+ Add row' }),
                el('span', { class: 'form-text ms-2', text: data.singleEntry ? 'This page is a single panel. Rows can add text above or below the videos.' : 'Rows make up this one entry and show together in one panel. For a separate item (such as another news story), go Back and add a new entry.' }));
        } else {
            foot.append(el('span', { class: 'form-text', text: 'Rows and pictures are shared by all languages; change them on the ' + nameOf(data.source) + ' tab. Only the text is translated.' }));
            if (data.canTranslate) {
                foot.append(' ', el('button', {
                    type: 'submit', form: 'entry-form', name: 'Command', value: 'translate:' + state.lang, class: 'btn btn-sm btn-outline-primary ms-2',
                    text: 'Save & auto-translate ' + state.lang.toUpperCase() + ' from ' + data.source.toUpperCase(),
                }));
            }
        }
        return foot;
    }
    const nameOf = code => (data.cultures.find(c => c.code === code) || { name: code }).name;

    // ---- row and item actions ---------------------------------------------------
    root.addEventListener('click', async e => {
        const target = e.target.closest('[data-act]');
        const rowEl = e.target.closest('[data-row]');

        if (rowEl && rowEl.dataset.row !== state.selectedRow) selectRow(rowEl.dataset.row);
        if (!target) return;

        const row = rowEl ? findRow(rowEl.dataset.row) : null;
        const itemEl = e.target.closest('[data-item]');
        const item = itemEl ? findItem(itemEl.dataset.item) : null;
        const rows = state.layout.rows;

        switch (target.dataset.act) {
            case 'lang':
                state.lang = target.dataset.lang;
                render();
                break;
            case 'format':
                setFormat(row, target.dataset.format);
                break;
            case 'row-up':
            case 'row-down': {
                const i = rows.indexOf(row), j = i + (target.dataset.act === 'row-up' ? -1 : 1);
                if (j < 0 || j >= rows.length) return;
                [rows[i], rows[j]] = [rows[j], rows[i]];
                markDirty(); render();
                break;
            }
            case 'row-remove':
                if (rows.length === 1) return;
                if (!await AdminUi.ask('Remove row ' + (rows.indexOf(row) + 1) + ' and everything in it?' + (data.cultures.length > 1 ? ' (In every language.)' : ''), { ok: 'Remove row', danger: true })) return;
                dropTexts(row.items.map(i => i.id));
                { const at = rows.indexOf(row); rows.splice(at, 1); state.selectedRow = rows[Math.min(at, rows.length - 1)].id; }
                markDirty(); render();
                break;
            case 'row-add': {
                const r = newRow();
                rows.push(r);
                state.selectedRow = r.id;
                markDirty(); render();
                root.querySelector('[data-row="' + r.id + '"]').scrollIntoView({ behavior: 'smooth', block: 'center' });
                break;
            }
            case 'make-text':
                item.type = 'text';
                markDirty(); render();
                root.querySelector('[data-text="' + item.id + '"]').focus();
                break;
            case 'make-image':
            case 'image-replace':
                pickFile(item);
                break;
            case 'image-resize':
                openResize({ url: '/media/' + item.image, width: item.width, height: item.height, isPng: /\.png$/.test(item.image) }, item);
                break;
            case 'image-details':
                openDetails(item);
                break;
            case 'make-gallery':
                Object.assign(item, { type: 'gallery', photos: [], align: 'center' });
                markDirty(); render();
                break;
            case 'gallery-add':
                pickPhotos(item);
                break;
            case 'make-videos':
                Object.assign(item, { type: 'videos', videos: [], align: 'center' });
                markDirty(); render();
                break;
            case 'video-add':
                addVideo(item);
                break;
            case 'video-left':
            case 'video-right': {
                const i = Number(target.closest('[data-video]').dataset.video), j = i + (target.dataset.act === 'video-left' ? -1 : 1);
                if (j < 0 || j >= item.videos.length) return;
                [item.videos[i], item.videos[j]] = [item.videos[j], item.videos[i]];
                markDirty(); render();
                break;
            }
            case 'video-remove': {
                const i = Number(target.closest('[data-video]').dataset.video);
                const name = item.videos[i].title ? '"' + item.videos[i].title + '"' : 'video ' + (i + 1);
                if (!await AdminUi.ask('Remove ' + name + ' from the page?', { ok: 'Remove video', danger: true })) return;
                item.videos.splice(i, 1);
                markDirty(); render();
                break;
            }
            case 'video-title': {
                const v = item.videos[Number(target.closest('[data-video]').dataset.video)];
                const text = await AdminUi.askText('Title shown under the video (the same in every language). Leave it empty for none.', v.title || '', { ok: 'Save title' });
                if (text == null) return;
                v.title = text.trim().slice(0, 200);
                markDirty(); render();
                break;
            }
            case 'gallery-align':
                item.align = target.dataset.align;
                markDirty(); render();
                break;
            case 'photo-left':
            case 'photo-right': {
                const i = Number(target.closest('[data-photo]').dataset.photo), j = i + (target.dataset.act === 'photo-left' ? -1 : 1);
                if (j < 0 || j >= item.photos.length) return;
                [item.photos[i], item.photos[j]] = [item.photos[j], item.photos[i]];
                markDirty(); render();
                break;
            }
            case 'photo-remove': {
                const i = Number(target.closest('[data-photo]').dataset.photo);
                if (!await AdminUi.ask('Remove photo ' + (i + 1) + ' from the gallery?', { ok: 'Remove photo', danger: true })) return;
                item.photos.splice(i, 1);
                markDirty(); render();
                break;
            }
            case 'photo-details':
                openDetails(item.photos[Number(target.closest('[data-photo]').dataset.photo)], false);
                break;
            case 'item-clear': {
                const what = { image: 'this picture', gallery: 'this gallery and all its photos', videos: 'these videos', text: 'this text' }[item.type] || 'this item';
                if (itemHasContent(item) && !await AdminUi.ask('Remove ' + what + '?' + (item.type !== 'image' && data.cultures.length > 1 ? ' (In every language.)' : ''), { ok: 'Remove', danger: true })) return;
                dropTexts([item.id]);
                Object.assign(item, { type: 'empty', image: undefined, width: undefined, height: undefined, alt: undefined, link: undefined, photos: undefined, videos: undefined, align: undefined });
                markDirty(); render();
                break;
            }
        }
    });

    // Gallery headings (plain text, per language).
    root.addEventListener('input', e => {
        const input = e.target.closest('[data-heading]');
        if (!input) return;
        state.texts[state.lang][input.dataset.heading] = input.value;
        markDirty();
    });

    // The toolbar acts on whichever was clicked into last: a text item or a gallery heading.
    let activeHeading = null;
    root.addEventListener('focusin', e => {
        if (e.target.closest('.ee-text')) activeHeading = null;
        else if (e.target.matches('[data-heading]')) { activeHeading = e.target; queueMicrotask(showFontAtCursor); } // after the row is selected
    });

    // The heading being styled, if the toolbar is acting on one in the row being edited.
    function headingTarget() {
        if (!activeHeading || !document.body.contains(activeHeading) || !activeHeading.closest('.ee-row.is-selected')) return null;
        const id = activeHeading.dataset.heading;
        const item = state.layout.rows.flatMap(r => r.items).find(i => i.id === id);
        return item ? { input: activeHeading, item } : null;
    }

    function setHeadingStyle(target, changes) {
        Object.entries(changes).forEach(([k, v]) => { if (v) target.item[k] = v; else delete target.item[k]; });
        styleHeadingInput(target.input, target.item);
        target.input.focus();
        markDirty();
    }

    // Keyboard users select a row by tabbing into it.
    root.addEventListener('focusin', e => {
        const rowEl = e.target.closest('[data-row]');
        if (rowEl && rowEl.dataset.row !== state.selectedRow && !e.target.closest('.ee-row-tools')) {
            selectRow(rowEl.dataset.row);
        }
    });

    function selectRow(id) {
        state.selectedRow = id;
        // The row tools are shown for the selected row by CSS; the toolbar is moved into it
        // (moving the element, rather than re-rendering, keeps the cursor where it was clicked).
        root.querySelectorAll('.ee-row').forEach(r => r.classList.toggle('is-selected', r.dataset.row === id));
        const bar = root.querySelector('.ee-toolbar');
        if (bar) {
            closeColourMenu();
            placeToolbar(bar);
        }
    }

    function placeToolbar(bar) {
        const rowEl = root.querySelector('[data-row="' + state.selectedRow + '"]');
        if (rowEl) rowEl.querySelector('.ee-grid').before(bar);
    }

    async function setFormat(row, formatId) {
        const f = formatOf(formatId);
        if (f.id === row.format) return;
        const gallery = row.items.find(isWide); // a gallery or video grid
        if (gallery) {
            // Keep the gallery in the part of the new layout that has room for it (the menu blocks layouts with none).
            if (!(f.id in GALLERY_SLOT)) return;
            const others = row.items.filter(i => i !== gallery);
            const keep = others.slice(0, f.count - 1);
            const dropped = others.slice(f.count - 1);
            if (dropped.some(itemHasContent) &&
                !await AdminUi.ask('This layout has room for the ' + (gallery.type === 'videos' ? 'videos' : 'gallery') + ' only. The other item in this row will be removed. Continue?', { ok: 'Change layout', danger: true })) return;
            dropTexts(dropped.map(i => i.id));
            while (keep.length < f.count - 1) keep.push(newItem());
            keep.splice(GALLERY_SLOT[f.id], 0, gallery);
            row.items = keep;
            row.format = f.id;
            markDirty(); render();
            return;
        }
        if (row.items.length > f.count) {
            const dropped = row.items.slice(f.count);
            if (dropped.some(itemHasContent) &&
                !await AdminUi.ask('This layout has fewer items. The last ' + (dropped.length === 1 ? 'item' : dropped.length + ' items') + ' in this row will be removed. Continue?', { ok: 'Change layout', danger: true })) return;
            dropTexts(dropped.map(i => i.id));
            row.items = row.items.slice(0, f.count);
        }
        while (row.items.length < f.count) row.items.push(newItem());
        row.format = f.id;
        markDirty(); render();
    }

    // ---- text editing -----------------------------------------------------------
    let savedRange = null;
    let activeArea = null;

    document.addEventListener('selectionchange', () => {
        const sel = window.getSelection();
        if (!sel || sel.rangeCount === 0) return;
        const node = sel.anchorNode;
        const area = node && (node.nodeType === 1 ? node : node.parentElement)?.closest('.ee-text');
        if (area && root.contains(area)) {
            savedRange = sel.getRangeAt(0).cloneRange();
            activeArea = area;
            showFontAtCursor();
        }
    });

    // Sets the font dropdown to the font of the text at the start of the selection.
    const fontKey = v => v.replace(/["'\s]/g, '').toLowerCase();
    function showFontAtCursor() {
        const select = root.querySelector('.ee-toolbar [data-cmd="font"]');
        if (!select) return;
        const h = headingTarget();
        if (h) { select.value = !h.item.headingFont || h.item.headingFont === data.defaultFont ? '-' : h.item.headingFont; return; }
        if (!activeArea || !savedRange) return;
        let n = savedRange.startContainer;
        if (n.nodeType !== 1) n = n.parentElement;
        let stack = '';
        for (; n && n !== activeArea && activeArea.contains(n); n = n.parentElement) {
            if (n.style && n.style.fontFamily) { stack = n.style.fontFamily; break; }
        }
        const key = fontKey(stack);
        const match = key && data.fonts.find(f => fontKey(f.stack) === key || fontKey(f.stack).split(',')[0] === key.split(',')[0]);
        select.value = !match || match.stack === data.defaultFont ? '-' : match.stack;
    }

    function restoreSelection() {
        // Only text in the row being edited: the toolbar belongs to that row.
        if (!activeArea || !document.body.contains(activeArea) || !activeArea.closest('.ee-row.is-selected')) return false;
        activeArea.focus();
        if (savedRange) {
            const sel = window.getSelection();
            sel.removeAllRanges();
            sel.addRange(savedRange);
        }
        return true;
    }

    function syncArea(area) {
        // Firefox writes align="center"; keep alignment as a style the sanitiser understands.
        area.querySelectorAll('[align]').forEach(n => { n.style.textAlign = n.getAttribute('align'); n.removeAttribute('align'); });
        const html = area.innerHTML;
        state.texts[state.lang][area.dataset.text] = textIsNonEmpty(html) ? html : '';
        markDirty();
    }

    root.addEventListener('input', e => {
        const area = e.target.closest('.ee-text');
        if (area) syncArea(area);
    });

    root.addEventListener('focusin', e => {
        if (e.target.closest('.ee-text')) {
            document.execCommand('defaultParagraphSeparator', false, 'p');
            document.execCommand('styleWithCSS', false, false);
        }
    });

    // Paste as plain text, so formatting copied from other sites or Word doesn't come along.
    root.addEventListener('paste', e => {
        if (!e.target.closest('.ee-text')) return;
        e.preventDefault();
        const text = (e.clipboardData || window.clipboardData).getData('text/plain');
        document.execCommand('insertText', false, text);
    });

    // Toolbar buttons must not steal the selection from the text.
    root.addEventListener('mousedown', e => {
        if (e.target.closest('.ee-toolbar button')) e.preventDefault();
    });

    // Colour menu: a preset swatch, or "Default colour" (removes the colour).
    root.addEventListener('click', e => {
        const sw = e.target.closest('.ee-toolbar [data-color]');
        if (!sw) return;
        closeColourMenu();
        const h = headingTarget();
        if (h) {
            setHeadingStyle(h, { headingColor: sw.dataset.color });
            if (sw.dataset.color) setLastColour(sw.dataset.color);
            return;
        }
        if (!restoreSelection()) { flashToolbarHint(); return; }
        if (window.getSelection().isCollapsed) { AdminUi.notice('Select some text first.'); return; }
        applyStyle('color', sw.dataset.color);
        if (sw.dataset.color) setLastColour(sw.dataset.color);
        syncArea(activeArea);
    });

    function setLastColour(value) {
        state.lastColour = value;
        const a = root.querySelector('.ee-color-a');
        if (a) a.style.textDecorationColor = value;
    }

    function closeColourMenu() {
        const toggle = root.querySelector('.ee-color [data-bs-toggle="dropdown"]');
        if (toggle) bootstrap.Dropdown.getOrCreateInstance(toggle).hide();
    }

    root.addEventListener('click', async e => {
        const b = e.target.closest('.ee-toolbar button[data-cmd]');
        if (!b) return;
        const h = headingTarget();
        if (h) { headingCommand(h, b.dataset.cmd); return; }
        if (!restoreSelection()) { flashToolbarHint(); return; }
        const cmd = b.dataset.cmd;
        if (cmd === 'link') {
            const url = await AdminUi.askText('Link address (https://… or mailto:…)', 'https://', { ok: 'Add link' });
            if (!url) return;
            if (!/^(https:\/\/[^\s]+|mailto:[^\s]+)$/i.test(url.trim())) { AdminUi.notice('Please enter a full address starting with https:// (or mailto:).'); return; }
            restoreSelection();
            if (window.getSelection().isCollapsed) document.execCommand('insertText', false, url.trim());
            document.execCommand('createLink', false, url.trim());
        } else {
            document.execCommand(cmd, false, null);
        }
        syncArea(activeArea);
    });

    root.addEventListener('change', e => {
        const c = e.target.closest('.ee-toolbar [data-cmd]');
        if (!c) return;
        const value = c.value;
        if (c.dataset.cmd === 'size') c.value = '';
        if (c.dataset.cmd === 'color') closeColourMenu();
        const h = headingTarget();
        if (h) {
            switch (c.dataset.cmd) {
                case 'font': setHeadingStyle(h, { headingFont: value === '-' ? '' : value }); break;
                case 'size': if (value) setHeadingStyle(h, { headingSize: value }); break;
                case 'color': setHeadingStyle(h, { headingColor: value }); setLastColour(value); break;
            }
            return;
        }
        if (!restoreSelection()) { flashToolbarHint(); return; }
        if (window.getSelection().isCollapsed) { AdminUi.notice('Select some text first.'); showFontAtCursor(); return; }
        switch (c.dataset.cmd) {
            case 'font': applyStyle('fontFamily', value === '-' ? '' : value); break;
            case 'size': if (value) applyStyle('fontSize', value); break;
            case 'color': applyStyle('color', value); setLastColour(value); break;
        }
        syncArea(activeArea);
    });

    // A heading is styled as a whole: alignment and Clear work on it; the rest are for text items only.
    function headingCommand(h, cmd) {
        const align = { justifyLeft: 'left', justifyCenter: 'center', justifyRight: 'right' }[cmd];
        if (align) {
            h.item.align = align;
            markDirty(); render();
            const input = root.querySelector('[data-heading="' + h.item.id + '"]');
            if (input) input.focus();
        } else if (cmd === 'removeFormat') {
            setHeadingStyle(h, { headingColor: '', headingFont: '', headingSize: '' });
        } else {
            AdminUi.notice('A gallery or video heading takes a font, size, colour and alignment for the whole heading. Bold, lists and links are for text items.');
            h.input.focus();
        }
    }

    // Wraps the selection in <span style="prop: value"> (or removes prop when value is empty).
    // Uses a marker font name so every browser produces the same markup, then swaps it for a span.
    function applyStyle(prop, value) {
        document.execCommand('styleWithCSS', false, false);
        document.execCommand('fontName', false, MARKER);
        const marked = Array.from(activeArea.querySelectorAll('font[face="' + MARKER + '"], [style*="' + MARKER + '"]'));
        let last = null;
        marked.forEach(m => {
            // The new value replaces the same property on anything inside.
            m.querySelectorAll('[style]').forEach(n => { n.style[prop] = ''; if (!n.getAttribute('style')) n.removeAttribute('style'); });
            if (m.tagName === 'FONT') {
                if (value) {
                    const span = document.createElement('span');
                    span.style[prop] = value;
                    while (m.firstChild) span.append(m.firstChild);
                    m.replaceWith(span);
                    last = span;
                } else {
                    const parent = m.parentNode;
                    while (m.firstChild) parent.insertBefore(m.firstChild, m);
                    m.remove();
                }
            } else {
                m.style.fontFamily = '';
                if (value) m.style[prop] = value;
                if (!m.getAttribute('style')) m.removeAttribute('style');
                last = m;
            }
        });
        if (last) {
            const range = document.createRange();
            range.selectNodeContents(last);
            const sel = window.getSelection();
            sel.removeAllRanges(); sel.addRange(range);
            savedRange = range.cloneRange();
        }
    }

    function flashToolbarHint() {
        const bar = root.querySelector('.ee-toolbar');
        bar.classList.add('ee-hint');
        setTimeout(() => bar.classList.remove('ee-hint'), 1200);
        AdminUi.notice('Click into a text item and select some text first.');
    }

    // ---- pictures ---------------------------------------------------------------
    const resizeModalEl = document.getElementById('ee-resize');
    const resizeModal = new bootstrap.Modal(resizeModalEl);
    const rImg = document.getElementById('ee-resize-img');
    const rWidth = document.getElementById('ee-resize-width');
    const rRange = document.getElementById('ee-resize-range');
    const rHeight = document.getElementById('ee-resize-height');
    const rInfo = document.getElementById('ee-resize-info');
    const rPresets = document.getElementById('ee-resize-presets');
    const rError = document.getElementById('ee-resize-error');
    const rOk = document.getElementById('ee-resize-ok');
    let resizeJob = null;

    function pickFile(item) {
        const input = el('input', { type: 'file', accept: 'image/jpeg,image/png,image/webp,image/gif' });
        input.addEventListener('change', () => {
            const file = input.files && input.files[0];
            if (file) openResize({ file }, item);
        });
        input.click();
    }

    function openResize(source, item) {
        const url = source.file ? URL.createObjectURL(source.file) : source.url;
        const img = new Image();
        img.onload = () => {
            const w = img.naturalWidth, h = img.naturalHeight;
            const isNew = !!source.file;
            resizeJob = { img, file: source.file, item, w, h, isPng: source.file ? source.file.type === 'image/png' : source.isPng, url };
            rImg.src = url;
            rError.textContent = '';
            rInfo.textContent = (isNew ? 'Original: ' : 'Current size: ') + w + ' × ' + h + ' pixels' +
                (source.file ? ' (' + (source.file.size / 1048576).toFixed(1) + ' MB)' : '') + '.';
            rWidth.max = rRange.max = w;
            rWidth.min = rRange.min = Math.min(50, w);
            setWidth(isNew ? Math.min(w, 1600) : w);
            rPresets.replaceChildren(...[w, 2000, 1600, 1200, 800, 400].filter((p, i, a) => p <= w && a.indexOf(p) === i).map(p =>
                el('button', { type: 'button', class: 'btn btn-sm btn-outline-secondary', 'data-width': p, text: p === w ? 'Full size (' + w + ')' : String(p) })));
            rOk.disabled = false;
            rOk.textContent = isNew ? 'Use picture' : 'Resize';
            resizeModal.show();
        };
        img.onerror = () => AdminUi.notice('That file could not be opened as a picture.', 'error');
        img.src = url;
    }

    function setWidth(w) {
        const job = resizeJob;
        w = Math.max(Number(rWidth.min), Math.min(job.w, Math.round(Number(w) || job.w)));
        rWidth.value = rRange.value = w;
        rHeight.textContent = Math.max(1, Math.round(job.h * w / job.w));
    }
    rWidth.addEventListener('input', () => { if (resizeJob && rWidth.value) setWidth(rWidth.value); });
    rRange.addEventListener('input', () => resizeJob && setWidth(rRange.value));
    rPresets.addEventListener('click', e => { const b = e.target.closest('[data-width]'); if (b) setWidth(b.dataset.width); });
    resizeModalEl.addEventListener('hidden.bs.modal', () => {
        if (resizeJob && resizeJob.file) URL.revokeObjectURL(resizeJob.url);
        resizeJob = null;
    });

    rOk.addEventListener('click', async () => {
        const job = resizeJob;
        if (!job) return;
        const w = Number(rWidth.value), h = Math.max(1, Math.round(job.h * w / job.w));
        rOk.disabled = true; rOk.textContent = 'Uploading…'; rError.textContent = '';
        try {
            let blob, name;
            if (job.file && job.file.type === 'image/gif' && w === job.w) {
                blob = job.file; name = 'picture.gif'; // keep animation: upload as is
            } else {
                // Redrawing also strips camera data (such as GPS location) from photos.
                const type = job.isPng ? 'image/png' : 'image/jpeg';
                blob = await drawResized(job.img, w, h, type);
                name = type === 'image/png' ? 'picture.png' : 'picture.jpg';
            }
            if (blob.size > data.maxUploadBytes) throw new Error('The picture is still too large (' + (blob.size / 1048576).toFixed(1) + ' MB). Try a smaller width.');

            const json = await uploadBlob(blob, job.file ? job.file.name.replace(/\.[^.]+$/, '') + name.slice(name.lastIndexOf('.')) : name, w, h);

            Object.assign(job.item, { type: 'image', image: json.file, width: json.width, height: json.height });
            if (job.item.alt === undefined) job.item.alt = '';
            dropTexts([job.item.id]);
            markDirty();
            resizeModal.hide();
            render();
        } catch (err) {
            rError.textContent = err.message || String(err);
            rOk.disabled = false; rOk.textContent = 'Try again';
        }
    });

    async function uploadBlob(blob, fileName, w, h) {
        const body = new FormData();
        body.append('file', blob, fileName);
        body.append('width', w);
        body.append('height', h);
        body.append('__RequestVerificationToken', token());
        const res = await fetch(data.uploadUrl, { method: 'POST', body, credentials: 'same-origin' });
        const json = await res.json().catch(() => ({}));
        if (!res.ok) throw new Error(json.error || 'Upload failed (' + res.status + ').');
        return json;
    }

    // ---- gallery photos -----------------------------------------------------------
    // Several files can be chosen at once. Each is resized here (no dialog): the photo to at most
    // PHOTO_MAX_EDGE on its longest side, and a thumbnail for the grid. Both are uploaded, one photo at a time.
    const uploading = new Map(); // gallery item id → progress text

    function pickPhotos(item) {
        const input = el('input', { type: 'file', accept: 'image/jpeg,image/png,image/webp,image/gif', multiple: true });
        input.addEventListener('change', () => {
            const files = Array.from(input.files || []);
            if (files.length) addPhotos(item, files);
        });
        input.click();
    }

    function setGalleryStatus(item, text) {
        if (text) uploading.set(item.id, text); else uploading.delete(item.id);
        const status = root.querySelector('[data-gallery-status="' + item.id + '"]');
        if (status) status.textContent = text;
        const add = status && status.parentElement.querySelector('[data-act="gallery-add"]');
        if (add) add.disabled = !!text || (item.photos || []).length >= MAX_PHOTOS;
    }

    async function addPhotos(item, files) {
        const room = MAX_PHOTOS - item.photos.length;
        if (files.length > room) {
            AdminUi.notice('A gallery can have at most ' + MAX_PHOTOS + ' photos, so only the first ' + Math.max(room, 0) + ' will be added.');
            files = files.slice(0, Math.max(room, 0));
        }
        const failed = [];
        for (let n = 0; n < files.length; n++) {
            setGalleryStatus(item, 'Adding photo ' + (n + 1) + ' of ' + files.length + '…');
            try {
                item.photos.push(await preparePhoto(files[n]));
                markDirty();
                render();
            } catch (err) {
                failed.push(files[n].name + ': ' + (err.message || err));
            }
        }
        setGalleryStatus(item, '');
        render();
        if (failed.length) AdminUi.notice('These photos could not be added:\n\n' + failed.join('\n'), 'error');
    }

    async function preparePhoto(file) {
        const url = URL.createObjectURL(file);
        try {
            const img = await new Promise((resolve, reject) => {
                const i = new Image();
                i.onload = () => resolve(i);
                i.onerror = () => reject(new Error('not a picture this browser can open'));
                i.src = url;
            });
            const w0 = img.naturalWidth, h0 = img.naturalHeight;
            const type = file.type === 'image/png' ? 'image/png' : 'image/jpeg';
            const ext = type === 'image/png' ? '.png' : '.jpg';
            const base = file.name.replace(/\.[^.]+$/, '');

            const scale = Math.min(1, PHOTO_MAX_EDGE / Math.max(w0, h0));
            const w = Math.max(1, Math.round(w0 * scale)), h = Math.max(1, Math.round(h0 * scale));
            const full = await drawResized(img, w, h, type); // redrawing also strips camera data such as GPS location
            if (full.size > data.maxUploadBytes) throw new Error('too large');
            const photo = await uploadBlob(full, base + ext, w, h);

            const tScale = Math.min(1, THUMB_MIN_EDGE / Math.min(w0, h0));
            const tw = Math.max(1, Math.round(w0 * tScale)), th = Math.max(1, Math.round(h0 * tScale));
            const thumb = await uploadBlob(await drawResized(img, tw, th, type), base + '-thumb' + ext, tw, th);

            return { image: photo.file, width: photo.width, height: photo.height, thumb: thumb.file, alt: '' };
        } finally {
            URL.revokeObjectURL(url);
        }
    }

    function drawResized(img, w, h, type) {
        // Halve in steps first: a single big downscale looks jagged.
        let src = img, sw = img.naturalWidth, sh = img.naturalHeight;
        while (sw / 2 >= w) {
            const c = document.createElement('canvas');
            c.width = Math.round(sw / 2); c.height = Math.round(sh / 2);
            const cx = c.getContext('2d');
            cx.imageSmoothingQuality = 'high';
            cx.drawImage(src, 0, 0, c.width, c.height);
            src = c; sw = c.width; sh = c.height;
        }
        const canvas = document.createElement('canvas');
        canvas.width = w; canvas.height = h;
        const ctx = canvas.getContext('2d');
        if (type === 'image/jpeg') { ctx.fillStyle = '#ffffff'; ctx.fillRect(0, 0, w, h); }
        ctx.imageSmoothingQuality = 'high';
        ctx.drawImage(src, 0, 0, w, h);
        return new Promise((resolve, reject) =>
            canvas.toBlob(b => b ? resolve(b) : reject(new Error('The picture could not be resized.')), type, 0.86));
    }

    const detailsModalEl = document.getElementById('ee-details');
    const detailsModal = new bootstrap.Modal(detailsModalEl);
    const dAlt = document.getElementById('ee-details-alt');
    const dLink = document.getElementById('ee-details-link');
    const dError = document.getElementById('ee-details-error');
    const dLinkGroup = dLink.closest('div');
    let detailsItem = null, detailsWithLink = true;

    // Pictures have a description and a link; gallery photos (withLink false) just a description.
    function openDetails(item, withLink = true) {
        detailsItem = item;
        detailsWithLink = withLink;
        dLinkGroup.hidden = !withLink;
        document.getElementById('ee-details-title').textContent = withLink ? 'Picture details' : 'Photo description';
        dAlt.value = item.alt || '';
        dLink.value = item.link || '';
        dError.textContent = '';
        detailsModal.show();
    }
    detailsModalEl.addEventListener('shown.bs.modal', () => dAlt.focus());
    document.getElementById('ee-details-ok').addEventListener('click', () => {
        const link = dLink.value.trim();
        if (detailsWithLink && link && link !== 'https://' && !/^https:\/\/[^\s]+$/i.test(link)) { dError.textContent = 'The link must start with https://'; return; }
        detailsItem.alt = dAlt.value.trim();
        if (detailsWithLink) detailsItem.link = link && link !== 'https://' ? link : undefined;
        markDirty();
        detailsModal.hide();
        render();
    });

    // ---- dates ------------------------------------------------------------------
    document.querySelectorAll('[data-clear]').forEach(b => b.addEventListener('click', () => {
        const input = document.querySelector(b.dataset.clear);
        if (input) { input.value = ''; markDirty(); }
    }));
    form.addEventListener('input', markDirty);

    // ---- saving -----------------------------------------------------------------
    let saveConfirmed = false;
    form.addEventListener('submit', e => {
        if (uploading.size > 0 && !saveConfirmed) {
            e.preventDefault();
            const submitter = e.submitter;
            AdminUi.ask('Photos are still being added to a gallery. Save now, without the ones not added yet?', { ok: 'Save now' }).then(yes => {
                if (!yes) return;
                saveConfirmed = true;
                form.requestSubmit(submitter);
            });
            return;
        }
        saveConfirmed = false;
        const ids = new Set();
        state.layout.rows.forEach(r => r.items.forEach(i => { if (i.type === 'text' || hasHeading(r, i)) ids.add(i.id); }));
        const texts = {};
        data.cultures.forEach(c => {
            texts[c.code] = {};
            ids.forEach(id => { texts[c.code][id] = state.texts[c.code][id] || ''; });
        });
        document.getElementById('editor-json').value = JSON.stringify({ layout: state.layout, texts });
        state.dirty = false;
    });

    window.addEventListener('beforeunload', e => {
        if (state.dirty) { e.preventDefault(); e.returnValue = ''; }
    });

    render();
})();
