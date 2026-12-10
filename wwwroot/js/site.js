// BobSite public site.
// No inline scripts or handlers (the Content-Security-Policy blocks them): everything is wired up here.
(function () {
    'use strict';

    // ---- Gallery viewer --------------------------------------------------------
    // Each gallery is a list of thumbnails linking to the full photos ([data-gallery]). Clicking one opens the
    // full photo; arrows (buttons, keyboard or swiping) move through that gallery's photos, wrapping at the ends.
    const ICONS = {
        prev: '<path d="M15 5l-7 7 7 7"/>',
        next: '<path d="M9 5l7 7-7 7"/>',
        close: '<path d="M6 6l12 12M18 6L6 18"/>',
    };
    const icon = name => '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">' + ICONS[name] + '</svg>';

    let dialog = null, img, caption, count, links = [], index = 0;

    function build() {
        dialog = document.createElement('dialog');
        dialog.className = 'lightbox';
        dialog.setAttribute('aria-label', 'Photo viewer');
        dialog.innerHTML =
            '<figure class="lightbox-figure"><img class="lightbox-img" alt="" /><figcaption class="lightbox-caption"></figcaption></figure>' +
            '<span class="lightbox-count" aria-live="polite"></span>' +
            '<button type="button" class="lightbox-btn lightbox-prev" aria-label="Previous photo" title="Previous photo">' + icon('prev') + '</button>' +
            '<button type="button" class="lightbox-btn lightbox-next" aria-label="Next photo" title="Next photo">' + icon('next') + '</button>' +
            '<button type="button" class="lightbox-btn lightbox-close" aria-label="Close" title="Close">' + icon('close') + '</button>';
        document.body.append(dialog);
        img = dialog.querySelector('.lightbox-img');
        caption = dialog.querySelector('.lightbox-caption');
        count = dialog.querySelector('.lightbox-count');

        dialog.querySelector('.lightbox-prev').addEventListener('click', () => show(index - 1));
        dialog.querySelector('.lightbox-next').addEventListener('click', () => show(index + 1));
        dialog.querySelector('.lightbox-close').addEventListener('click', () => dialog.close());
        // Clicking the dark area around the photo closes it.
        dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
        dialog.addEventListener('keydown', e => {
            if (e.key === 'ArrowLeft') { e.preventDefault(); show(index - 1); }
            else if (e.key === 'ArrowRight') { e.preventDefault(); show(index + 1); }
        });
        dialog.addEventListener('close', () => { img.removeAttribute('src'); document.documentElement.style.overflow = ''; });

        // Swipe left/right on touch screens.
        let startX = null, startY = 0;
        dialog.addEventListener('pointerdown', e => { if (e.pointerType !== 'mouse') { startX = e.clientX; startY = e.clientY; } });
        dialog.addEventListener('pointerup', e => {
            if (startX === null) return;
            const dx = e.clientX - startX, dy = e.clientY - startY;
            startX = null;
            if (Math.abs(dx) > 50 && Math.abs(dx) > Math.abs(dy)) show(index + (dx < 0 ? 1 : -1));
        });
    }

    function show(i) {
        index = (i + links.length) % links.length;
        const link = links[index];
        const thumb = link.querySelector('img');
        img.src = link.href;
        img.alt = thumb ? thumb.alt : '';
        if (link.dataset.width && link.dataset.height) { img.width = link.dataset.width; img.height = link.dataset.height; }
        else { img.removeAttribute('width'); img.removeAttribute('height'); }
        caption.textContent = thumb ? thumb.alt : '';
        count.textContent = links.length > 1 ? (index + 1) + ' / ' + links.length : '';
        // Load the neighbours now, so moving on is instant.
        [index - 1, index + 1].forEach(n => { if (links.length > 1) new Image().src = links[(n + links.length) % links.length].href; });
    }

    document.addEventListener('click', e => {
        const link = e.target.closest('[data-gallery] a');
        if (!link || e.ctrlKey || e.metaKey || e.shiftKey || e.button !== 0) return;
        if (typeof HTMLDialogElement === 'undefined') return; // very old browser: just follow the link
        e.preventDefault();
        if (!dialog) build();
        links = Array.from(link.closest('[data-gallery]').querySelectorAll('a'));
        dialog.classList.toggle('lightbox-single', links.length < 2);
        show(links.indexOf(link));
        document.documentElement.style.overflow = 'hidden';
        dialog.showModal();
        dialog.querySelector(links.length > 1 ? '.lightbox-next' : '.lightbox-close').focus();
    });
    // ---- Videos ----------------------------------------------------------------
    // Each video is a thumbnail linking to YouTube ([data-video-embed]). Clicking one swaps it for YouTube's player,
    // playing in the same spot; starting another puts the first back to its thumbnail, so only one plays at a time.
    let playing = null; // { frame, thumb }

    function stopPlaying() {
        if (!playing) return;
        playing.frame.replaceWith(playing.thumb);
        playing = null;
    }

    document.addEventListener('click', e => {
        const thumb = e.target.closest('[data-video-embed]');
        if (!thumb || e.ctrlKey || e.metaKey || e.shiftKey || e.button !== 0) return;
        e.preventDefault();
        stopPlaying();
        const frame = document.createElement('iframe');
        frame.className = 'video-player';
        frame.src = thumb.dataset.videoEmbed;
        frame.title = thumb.dataset.videoTitle || 'Video';
        frame.allow = 'autoplay; encrypted-media; picture-in-picture; fullscreen';
        frame.allowFullscreen = true;
        // YouTube's player needs to know which site it is on.
        frame.referrerPolicy = 'strict-origin-when-cross-origin';
        thumb.replaceWith(frame);
        playing = { frame, thumb };
        frame.focus();
    });

    // ---- Background video ------------------------------------------------------
    // The layout only names the video (data-src); it starts loading once the page itself has loaded, so the text and
    // logo come first. The picture underneath shows until it plays, and stays if it can't play, for visitors who ask
    // for less motion, and for phones in data-saver mode.
    const bgVideo = document.querySelector('.site-bg-video[data-src]');
    if (bgVideo) {
        const layer = bgVideo.parentElement;
        const lessMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
        const saveData = navigator.connection && navigator.connection.saveData;

        const stop = () => { bgVideo.pause(); layer.classList.remove('is-playing'); };
        const start = () => {
            if (lessMotion.matches || saveData) return;
            if (!bgVideo.getAttribute('src')) {
                bgVideo.muted = true;   // browsers only autoplay silent video
                bgVideo.src = bgVideo.dataset.src;
            }
            const p = bgVideo.play();
            if (p && p.catch) p.catch(stop);   // autoplay refused (e.g. low-power mode): keep the picture
        };

        bgVideo.addEventListener('playing', () => layer.classList.add('is-playing'));
        bgVideo.addEventListener('error', stop);
        lessMotion.addEventListener('change', () => lessMotion.matches ? stop() : start());

        if (document.readyState === 'complete') start();
        else window.addEventListener('load', start, { once: true });
    }
})();
