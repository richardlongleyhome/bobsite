// Confirmation prompts for destructive buttons: <button data-confirm="Are you sure?">
// (Wired up here rather than inline onclick, which the Content-Security-Policy blocks.)
document.addEventListener('click', function (e) {
    const el = e.target.closest('[data-confirm]');
    if (el && !window.confirm(el.getAttribute('data-confirm'))) {
        e.preventDefault();
        e.stopPropagation();
    }
}, true);
