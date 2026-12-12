// Admin → Settings → Menu lettering: keeps the preview in step with the chosen style and colours, keeps each colour box and its
// typed code in step, shows the right label for the second colour, and puts the standard colours back.
// Without this script the form still saves from the typed codes; the preview just shows what's saved.
(function () {
    'use strict';

    const form = document.querySelector('[data-menu-form]');
    if (!form) return;
    const preview = form.querySelector('[data-menu-preview]');
    const codes = [form.querySelector('#menuText'), form.querySelector('#menuEdge')];
    const pickerFor = code => form.querySelector(`[data-colour-for="${code.id}"]`);

    // A typed code as #rrggbb, or null while it's incomplete or wrong. The # may be left off.
    function clean(value) {
        let v = value.trim();
        if (v && v[0] !== '#') v = '#' + v;
        return /^#[0-9a-f]{6}$/i.test(v) ? v.toLowerCase() : null;
    }

    function update() {
        const checked = form.querySelector('input[name="menuStyle"]:checked');
        const key = checked ? checked.dataset.key : 'plain';
        preview.dataset.menuStyle = key;
        for (const code of codes) {
            const colour = clean(code.value) || clean(pickerFor(code).value);
            preview.style.setProperty(code.id === 'menuText' ? '--menu-text' : '--menu-edge', colour);
        }
        form.querySelectorAll('[data-edge-label]').forEach(el => {
            el.hidden = (el.dataset.edgeLabel === 'plain') !== (key === 'plain');
        });
    }

    for (const code of codes) {
        const picker = pickerFor(code);
        // Picking a colour fills in its code; typing a whole code moves the colour box to it.
        picker.addEventListener('input', () => { code.value = picker.value; });
        code.addEventListener('input', () => {
            const colour = clean(code.value);
            if (colour) picker.value = colour;
        });
        // Tidy the code when leaving the box (adds the #, lower case), or put back the last good colour.
        code.addEventListener('change', () => { code.value = clean(code.value) || picker.value; update(); });
    }

    form.querySelector('[data-menu-reset]').addEventListener('click', () => {
        for (const code of codes) {
            code.value = code.dataset.default;
            pickerFor(code).value = code.dataset.default;
        }
        update();
    });
    form.addEventListener('input', update);
    form.addEventListener('change', update);
    update();
})();
