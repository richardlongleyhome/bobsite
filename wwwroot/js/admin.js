// Admin dialogs in the admin's own style, instead of the browser's plain alert/confirm/prompt boxes.
//   AdminUi.notice(text, kind, opts)     a short message that fades away (top of the screen); opts: { delay, onHidden }
//   AdminUi.ask(text, { ok, danger })    a confirmation; resolves true (OK) or false
//   AdminUi.askText(text, value)         asks for one line of text; resolves the text, or null if cancelled
window.AdminUi = (function () {
    'use strict';

    function el(tag, cls, text) {
        const n = document.createElement(tag);
        if (cls) n.className = cls;
        if (text != null) n.textContent = text;
        return n;
    }

    // ---- notices ----
    let tray = null;
    function notice(text, kind, opts) {
        opts = opts || {};
        if (!tray) {
            tray = el('div', 'admin-notices');
            tray.setAttribute('aria-live', 'polite');
            document.body.append(tray);
        }
        const toast = el('div', 'toast admin-notice' + (kind === 'error' ? ' is-error' : ''));
        toast.setAttribute('role', kind === 'error' ? 'alert' : 'status');
        const body = el('div', 'd-flex align-items-start');
        const msg = el('div', 'toast-body', text);
        const close = el('button', 'btn-close me-2 mt-2');
        close.type = 'button';
        close.setAttribute('data-bs-dismiss', 'toast');
        close.setAttribute('aria-label', 'Close');
        body.append(msg, close);
        toast.append(body);
        tray.append(toast);
        // Longer messages stay up longer.
        const t = new bootstrap.Toast(toast, { delay: opts.delay || Math.min(4000 + text.length * 40, 12000) });
        toast.addEventListener('hidden.bs.toast', () => { toast.remove(); if (opts.onHidden) opts.onHidden(); });
        t.show();
    }

    // ---- modal (confirm / text) ----
    function modal(text, opts) {
        return new Promise(resolve => {
            const m = el('div', 'modal fade admin-dialog');
            m.tabIndex = -1;
            m.setAttribute('aria-modal', 'true');
            m.setAttribute('role', 'dialog');
            const content = el('div', 'modal-content');
            const bodyEl = el('div', 'modal-body');
            const p = el('p', 'admin-dialog-text mb-0', text);
            p.id = 'admin-dialog-text';
            m.setAttribute('aria-labelledby', p.id);
            bodyEl.append(p);

            let input = null;
            if (opts.input) {
                input = el('input', 'form-control mt-3');
                input.type = 'text';
                input.value = opts.value || '';
                input.setAttribute('aria-labelledby', p.id);
                bodyEl.append(input);
            }

            const footer = el('div', 'modal-footer');
            const cancel = el('button', 'btn btn-light', opts.cancel || 'Cancel');
            cancel.type = 'button';
            const ok = el('button', 'btn ' + (opts.danger ? 'btn-danger' : 'btn-primary'), opts.ok || 'OK');
            ok.type = 'button';
            footer.append(cancel, ok);
            content.append(bodyEl, footer);
            const dialog = el('div', 'modal-dialog modal-dialog-centered');
            dialog.append(content);
            m.append(dialog);
            document.body.append(m);

            let result = opts.input ? null : false;
            const bs = new bootstrap.Modal(m);
            const accept = () => { result = opts.input ? input.value : true; bs.hide(); };
            ok.addEventListener('click', accept);
            cancel.addEventListener('click', () => bs.hide());
            if (input) input.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); accept(); } });
            m.addEventListener('shown.bs.modal', () => {
                if (input) { input.focus(); input.select(); } else (opts.danger ? cancel : ok).focus();
            });
            m.addEventListener('hidden.bs.modal', () => { bs.dispose(); m.remove(); resolve(result); });
            bs.show();
        });
    }

    return {
        notice,
        ask: (text, opts) => modal(text, opts || {}),
        askText: (text, value, opts) => modal(text, Object.assign({ input: true, value, ok: 'OK' }, opts || {})),
    };
})();

// Confirmation for destructive buttons: <button data-confirm="Are you sure?">. The button's own label
// becomes the dialog's OK button. (Wired up here rather than inline onclick, which the security policy blocks.)
document.addEventListener('click', function (e) {
    const el = e.target.closest('[data-confirm]');
    if (!el) return;
    if (el.dataset.confirmed === '1') { delete el.dataset.confirmed; return; }
    e.preventDefault();
    e.stopPropagation();
    const danger = /danger/.test(el.className);
    AdminUi.ask(el.getAttribute('data-confirm'), { ok: el.textContent.trim() || 'OK', danger }).then(yes => {
        if (!yes) return;
        el.dataset.confirmed = '1';
        el.click();
    });
}, true);

// "Saved" messages from the server: shown as a pop-up that fades by itself, in place of a banner that stays (_StatusMessage.cshtml).
// With data-then-go (the entry editor after Save) the page is frozen while the message shows, then goes to that address
// when it fades or is closed. The address replaces this page in the history, so Back doesn't return to the editor.
document.querySelectorAll('[data-auto-notice]').forEach(function (el) {
    const next = el.getAttribute('data-then-go');
    if (next) {
        const main = document.querySelector('main');
        if (main) { main.inert = true; main.classList.add('is-leaving'); }
        AdminUi.notice(el.getAttribute('data-auto-notice'), null, { delay: 1800, onHidden: () => location.replace(next) });
    } else {
        AdminUi.notice(el.getAttribute('data-auto-notice'));
    }
    el.remove();
});

// Arriving from the editor (?saved=id): drop the marker from the address, so reloading doesn't highlight the entry again.
if (new URLSearchParams(location.search).has('saved')) {
    const url = new URL(location.href);
    url.searchParams.delete('saved');
    history.replaceState(null, '', url);
}
