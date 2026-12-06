// Admin → Settings → Background: live previews, the darkness slider and "keep in view" choice, and resizing chosen pictures before upload.
// Without this script the form still works: the original file is uploaded and checked on the server.
(function () {
    'use strict';

    const form = document.getElementById('background-form');
    if (!form) return;

    // Big enough to stay sharp on large screens, small enough to load quickly on phones.
    const MAX_EDGE = 2560;
    const QUALITY = 0.85;

    const slider = form.querySelector('#darkness');
    const sliderValue = form.querySelector('#darkness-value');
    const status = form.querySelector('#background-status');
    const submit = form.querySelector('button[type=submit]');
    const previews = {};
    form.querySelectorAll('[data-bg-preview]').forEach(p => {
        previews[p.dataset.bgPreview] = { el: p, url: p.dataset.current || null };
    });
    let busy = 0;

    // Matches BackgroundImage.Overlay on the server.
    function overlay() {
        const top = Number(slider.value) / 100;
        const bottom = Math.min(top + 0.1, 0.95);
        return `linear-gradient(rgba(0,0,0,${top}),rgba(0,0,0,${bottom}))`;
    }

    function focusPercent() {
        const checked = form.querySelector('input[name=focus]:checked');
        return checked ? checked.value : 50;
    }

    function paint() {
        sliderValue.textContent = slider.value + '%';
        for (const p of Object.values(previews)) {
            p.el.style.backgroundImage = p.url ? `${overlay()}, url("${p.url}")` : '';
            p.el.style.backgroundPosition = `center, center ${focusPercent()}%`;
            p.el.classList.toggle('has-picture', !!p.url);
        }
    }

    function setBusy(delta) {
        busy += delta;
        submit.disabled = busy > 0;
        status.textContent = busy > 0 ? 'Preparing picture…' : '';
    }

    function loadImage(file) {
        return new Promise((resolve, reject) => {
            const url = URL.createObjectURL(file);
            const img = new Image();
            img.onload = () => resolve({ img, url });
            img.onerror = () => { URL.revokeObjectURL(url); reject(new Error('That file isn\'t a picture this browser can open.')); };
            img.src = url;
        });
    }

    // Redrawing on a canvas makes the picture smaller and drops its camera data (including GPS location).
    async function resize(file) {
        const { img, url } = await loadImage(file);
        URL.revokeObjectURL(url);
        const scale = Math.min(1, MAX_EDGE / Math.max(img.naturalWidth, img.naturalHeight));
        const w = Math.round(img.naturalWidth * scale), h = Math.round(img.naturalHeight * scale);
        const canvas = document.createElement('canvas');
        canvas.width = w; canvas.height = h;
        const ctx = canvas.getContext('2d');
        ctx.fillStyle = '#000';           // transparent areas of a PNG become black, like the site behind them
        ctx.fillRect(0, 0, w, h);
        ctx.drawImage(img, 0, 0, w, h);
        const blob = await new Promise((resolve, reject) =>
            canvas.toBlob(b => b ? resolve(b) : reject(new Error('The picture could not be resized.')), 'image/jpeg', QUALITY));
        const name = file.name.replace(/\.[^.]*$/, '') + '.jpg';
        // A small copy for the preview, as a data: URL (the security policy allows those, not blob: URLs).
        const ps = Math.min(1, 640 / Math.max(w, h));
        const small = document.createElement('canvas');
        small.width = Math.round(w * ps); small.height = Math.round(h * ps);
        small.getContext('2d').drawImage(canvas, 0, 0, small.width, small.height);
        return { file: new File([blob], name, { type: 'image/jpeg' }), preview: small.toDataURL('image/jpeg', 0.8) };
    }

    form.querySelectorAll('[data-bg-input]').forEach(input => {
        input.addEventListener('change', async () => {
            const file = input.files && input.files[0];
            const preview = previews[input.dataset.bgInput];
            if (!file) return;
            setBusy(1);
            try {
                const { file: resized, preview: previewUrl } = await resize(file);
                // Put the resized copy in the form in place of the original.
                const dt = new DataTransfer();
                dt.items.add(resized);
                input.files = dt.files;
                preview.url = previewUrl;
                preview.el.querySelector('.bg-preview-empty')?.remove();
                paint();
            } catch (err) {
                input.value = '';
                AdminUi.notice(err.message, "error");
            } finally {
                setBusy(-1);
            }
        });
    });

    slider.addEventListener('input', paint);
    form.querySelectorAll('input[name=focus]').forEach(r => r.addEventListener('change', paint));
    paint();
})();
