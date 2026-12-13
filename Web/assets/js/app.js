/* Voxly Web – lekki JS bez zależności. Na bazie Maras TS3 Panel (MIT, © 2026 Maras). */
(() => {
    'use strict';
    const $ = (s, r = document) => r.querySelector(s);
    const $$ = (s, r = document) => [...r.querySelectorAll(s)];

    // Kolory rang i kanałów: wartość z atrybutu data-color trafia do zmiennej CSS (CSP nie pozwala na style="" w HTML).
    const paint = (root = document) => $$('[data-color]', root).forEach(el => el.style.setProperty('--c', el.dataset.color));
    paint();

    // Menu na telefonach
    $$('[data-toggle-sidebar]').forEach(b => b.addEventListener('click', () => document.body.classList.toggle('nav-open')));
    document.addEventListener('click', e => {
        if (document.body.classList.contains('nav-open') && !e.target.closest('.sidebar, [data-toggle-sidebar]')) {
            document.body.classList.remove('nav-open');
        }
    });

    // Pola zależne od wyboru: <select data-switch-fields="x"> pokazuje elementy [data-when="x"][data-value="..."]
    const syncSwitch = sel => $$(`[data-when="${CSS.escape(sel.dataset.switchFields)}"]`).forEach(el => { el.hidden = el.dataset.value !== sel.value; });
    $$('[data-switch-fields]').forEach(sel => { sel.addEventListener('change', () => syncSwitch(sel)); syncSwitch(sel); });

    // Okna dialogowe: data-dialog="nazwa" otwiera #dlg-nazwa i wypełnia pola z atrybutów data-* przycisku.
    document.addEventListener('click', e => {
        const opener = e.target.closest('[data-dialog]');
        if (opener) {
            if (opener.disabled) return;
            const dlg = document.getElementById('dlg-' + opener.dataset.dialog);
            if (!dlg) return;
            $('form', dlg)?.reset();
            for (const [key, value] of Object.entries(opener.dataset)) {
                if (key === 'dialog') continue;
                const input = dlg.querySelector(`[name="${CSS.escape(key)}"]`);
                if (input) input.value = value;
                $$(`[data-fill="${CSS.escape(key)}"]`, dlg).forEach(el => { el.textContent = value; });
            }
            // pola wyboru bitowego: <input type=checkbox value="4" data-bits="access"> + data-access="7" na przycisku
            $$('input[type=checkbox][data-bits]', dlg).forEach(cb => {
                const mask = opener.dataset[cb.dataset.bits];
                if (mask !== undefined) cb.checked = (parseInt(mask, 10) & parseInt(cb.value, 10)) !== 0;
            });
            // listy bez dopasowanej wartości dostają pierwszą opcję
            $$('select', dlg).forEach(sel => { if (sel.selectedIndex < 0) sel.selectedIndex = 0; });
            // select[data-exclude="klucz"]: blokuje opcję równą wartości data-klucz przycisku (np. obecny kanał osoby)
            $$('select[data-exclude]', dlg).forEach(sel => {
                const skip = opener.dataset[sel.dataset.exclude];
                [...sel.options].forEach(o => { o.disabled = skip !== undefined && o.value === skip; });
                if (sel.selectedOptions[0]?.disabled || sel.selectedIndex < 0) {
                    const free = [...sel.options].find(o => !o.disabled);
                    if (free) sel.value = free.value;
                }
            });
            // elementy z data-lobby-hide znikają przy edycji Lobby (bez hasła i listy dostępu)
            $$('[data-lobby-hide]', dlg).forEach(el => { el.hidden = opener.dataset.lobby === '1'; });
            $$('[data-switch-fields]', dlg).forEach(syncSwitch);
            paint(dlg);
            dlg.showModal();
            const first = dlg.querySelector('input:not([type=hidden]):not([type=checkbox]), textarea, select');
            if (first) first.focus();
            return;
        }
        if (e.target.closest('[data-close]')) {
            e.target.closest('dialog')?.close();
            return;
        }
        if (e.target instanceof HTMLDialogElement) e.target.close(); // klik w tło
    });

    // Potwierdzenia
    document.addEventListener('submit', e => {
        const msg = e.target.dataset?.confirm;
        if (msg && !window.confirm(msg)) e.preventDefault();
    });

    $$('select[data-autosubmit]').forEach(s => s.addEventListener('change', () => s.form.submit()));

    // Filtrowanie tabel (tekst + rodzaj zdarzenia)
    const applyFilters = table => {
        const text = ($(`[data-filter="#${table.id}"]`)?.value || '').toLowerCase();
        const level = $(`[data-level-target="#${table.id}"]`)?.value || '';
        $$('tbody tr', table).forEach(tr => {
            const okText = !text || tr.textContent.toLowerCase().includes(text);
            const okLevel = !level || tr.dataset.level === level;
            tr.hidden = !(okText && okLevel);
        });
    };
    $$('[data-filter], [data-level-target]').forEach(el => {
        const table = $(el.dataset.filter || el.dataset.levelTarget);
        if (table) el.addEventListener('input', () => applyFilters(table));
    });

    // Auto-odświeżanie podglądu na żywo
    const tree = $('#tree[data-refresh-url]');
    if (tree) {
        const every = Math.max(3, parseInt(tree.dataset.refreshSeconds, 10) || 10) * 1000;
        setInterval(async () => {
            if (document.hidden) return;
            try {
                const res = await fetch(tree.dataset.refreshUrl, { headers: { 'X-Requested-With': 'fetch' }, credentials: 'same-origin' });
                if (res.ok && res.headers.get('content-type')?.includes('text/html')) {
                    const html = await res.text();
                    if (!html.includes('<html')) { tree.innerHTML = html; paint(tree); }
                }
            } catch { /* sieć chwilowo niedostępna */ }
        }, every);
    }

    // Kanały: zmiana kolejności strzałkami albo przeciąganiem wiersza
    const dnd = $('#dnd-form');
    const table = $('#channels-table');
    if (dnd) {
        const go = (id, index) => { dnd.elements.id.value = id; dnd.elements.index.value = index; dnd.submit(); };
        document.addEventListener('click', e => {
            const btn = e.target.closest('[data-move]');
            if (btn && !btn.disabled) go(btn.dataset.cid, btn.dataset.index);
        });
        // przeciąganie tylko tam, gdzie jest mysz (na dotyku służą strzałki)
        if (table && window.matchMedia('(hover: hover) and (pointer: fine)').matches) {
            const rows = () => $$('tbody tr[data-cid]', table);
            rows().forEach(r => { r.draggable = true; });
            let drag = null;
            const clear = () => rows().forEach(r => r.classList.remove('drop-before', 'drop-after'));
            table.addEventListener('dragstart', e => {
                drag = e.target.closest('tr[data-cid]');
                if (!drag) return;
                drag.classList.add('dragging');
                e.dataTransfer.effectAllowed = 'move';
                e.dataTransfer.setData('text/plain', drag.dataset.cid);
            });
            table.addEventListener('dragover', e => {
                const tr = e.target.closest('tr[data-cid]');
                if (!drag || !tr || tr === drag) { clear(); return; }
                e.preventDefault();
                const box = tr.getBoundingClientRect();
                const after = (e.clientY - box.top) / box.height > 0.5;
                clear();
                tr.classList.add(after ? 'drop-after' : 'drop-before');
                tr.dataset.pos = after ? 'after' : 'before';
            });
            table.addEventListener('dragleave', e => { if (!table.contains(e.relatedTarget)) clear(); });
            table.addEventListener('drop', e => {
                const tr = e.target.closest('tr[data-cid]');
                if (!drag || !tr || tr === drag) return;
                e.preventDefault();
                const src = parseInt(drag.dataset.index, 10);
                let idx = parseInt(tr.dataset.index, 10) + (tr.dataset.pos === 'after' ? 1 : 0);
                if (src < idx) idx -= 1; // serwer najpierw wyjmuje kanał z listy
                go(drag.dataset.cid, idx);
            });
            table.addEventListener('dragend', () => { drag?.classList.remove('dragging'); drag = null; clear(); });
        }
    }

    // Znikające komunikaty (błędy zostają)
    $$('.toast.ok').forEach(t => setTimeout(() => { t.classList.add('fade'); setTimeout(() => t.remove(), 600); }, 9000));
})();
