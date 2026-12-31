// Renders the tabbed Manual / History & Date / Interactive Tutorial panel on every standalone
// arcade page by fetching the single-source-of-truth guide from /api/arcade-guides/{id}.

let styleLoaded = false;

function ensureStyle() {
    if (styleLoaded || typeof document === 'undefined' || !document.head?.appendChild) return;
    styleLoaded = true;
    const link = document.createElement('link');
    link.rel = 'stylesheet';
    link.href = '/handhelds/guide.css';
    document.head.appendChild(link);
}

function el(tag, attrs = {}, text = '') {
    const node = document.createElement(tag);
    for (const [k, v] of Object.entries(attrs)) {
        if (k === 'class') node.className = v;
        else node.setAttribute(k, v);
    }
    if (text) node.textContent = text;
    return node;
}

export async function mountArcadeGuide(id, host) {
    if (!id || !host || typeof host.appendChild !== 'function' || typeof host.querySelector !== 'function' || typeof fetch !== 'function') return;
    ensureStyle();
    let data;
    try {
        const res = await fetch(`/api/arcade-guides/${encodeURIComponent(id)}`);
        if (!res.ok) return;
        data = await res.json();
    } catch {
        return;
    }

    host.querySelector('.ag-card')?.remove();
    const card = el('section', { class: 'ag-card', 'aria-label': 'Game manual, history and tutorial' });
    const header = el('div', { class: 'ag-header' });
    const tabs = el('div', { class: 'ag-tabs', role: 'tablist' });
    const badge = el('span', { class: 'ag-year-badge' }, `${data.originalName} · ${data.yearLabel}`);
    const panel = el('div', { class: 'ag-panel', role: 'tabpanel' });

    let active = 'manual';
    let stepIdx = 0;

    function renderPanel() {
        panel.innerHTML = '';
        for (const btn of tabs.querySelectorAll('.ag-tab')) {
            btn.setAttribute('aria-selected', String(btn.dataset.tab === active));
        }

        if (active === 'manual') {
            panel.appendChild(el('h3', {}, 'Objective'));
            panel.appendChild(el('p', {}, data.objective));
            panel.appendChild(el('h3', {}, 'Controls'));
            const cul = el('ul');
            for (const c of data.controls ?? []) cul.appendChild(el('li', {}, c));
            panel.appendChild(cul);
            panel.appendChild(el('h3', {}, 'Tips'));
            const tul = el('ul');
            for (const t of data.tips ?? []) tul.appendChild(el('li', {}, t));
            panel.appendChild(tul);
        } else if (active === 'history') {
            const meta = el('div', { class: 'ag-meta' });
            for (const [label, val] of [
                ['Inspired by', data.originalName],
                ['Introduced', data.yearLabel],
                ['Era / Format', data.era],
                ['Origin / Maker', data.maker],
            ]) {
                const box = el('div');
                box.appendChild(el('span', {}, label));
                box.appendChild(el('strong', {}, val));
                meta.appendChild(box);
            }
            panel.appendChild(meta);
            panel.appendChild(el('h3', {}, 'Historical Notes'));
            panel.appendChild(el('p', {}, data.history));
        } else {
            const steps = data.tutorialSteps ?? [];
            const total = Math.max(1, steps.length);
            const prog = el('div', { class: 'ag-tut-progress' });
            const fill = el('i');
            fill.style.width = `${Math.round(((stepIdx + 1) / total) * 100)}%`;
            prog.appendChild(fill);
            panel.appendChild(prog);

            const box = el('div', { class: 'ag-tut-step' });
            box.appendChild(el('strong', {}, `Step ${stepIdx + 1} of ${total}`));
            box.appendChild(el('p', { style: 'margin:0.35rem 0 0' }, steps[stepIdx] ?? ''));
            panel.appendChild(box);

            const nav = el('div', { class: 'ag-tut-nav' });
            const prev = el('button', { type: 'button' }, '← Back');
            prev.disabled = stepIdx === 0;
            prev.addEventListener('click', () => { stepIdx = Math.max(0, stepIdx - 1); renderPanel(); });
            const next = el('button', { type: 'button' }, stepIdx >= total - 1 ? 'Restart ↺' : 'Next →');
            next.addEventListener('click', () => { stepIdx = stepIdx >= total - 1 ? 0 : stepIdx + 1; renderPanel(); });
            nav.append(prev, next);
            panel.appendChild(nav);
        }
    }

    for (const [idKey, label] of [['manual', '📖 Manual'], ['history', '📜 History'], ['tutorial', '🎓 Tutorial']]) {
        const b = el('button', { type: 'button', class: 'ag-tab', role: 'tab', 'data-tab': idKey }, label);
        b.addEventListener('click', () => { active = idKey; renderPanel(); });
        tabs.appendChild(b);
    }

    header.append(tabs, badge);
    card.append(header, panel);
    host.appendChild(card);
    renderPanel();
}
