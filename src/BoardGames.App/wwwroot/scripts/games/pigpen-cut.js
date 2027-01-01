// Pigpen Geometric Cipher (pigpen-cut) — 18th-century grid substitution cipher (B-075).
const CELLS = [
    { ch: 'A', path: 'M85,30 V80 H35', dot: false, options: ['A', 'B', 'C', 'E'] },
    { ch: 'E', path: 'M40,28 H88 V76 H40 Z', dot: false, options: ['B', 'E', 'H', 'N'] },
    { ch: 'I', path: 'M35,30 V80 H85', dot: false, options: ['C', 'G', 'I', 'L'] },
    { ch: 'J', path: 'M85,30 V80 H35', dot: true, options: ['A', 'J', 'K', 'N'] },
    { ch: 'N', path: 'M40,28 H88 V76 H40 Z', dot: true, options: ['E', 'M', 'N', 'Q'] },
    { ch: 'S', path: 'M35,28 L64,74 L93,28', dot: false, options: ['S', 'T', 'U', 'V'] },
];

export function createPigpenCut({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Decode the engraved Pigpen geometric pen shape (dot marks grid 2).';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Cracked' : `Glyph ${idx + 1}/${CELLS.length}`; },
        get over() { return over; },
        get current() { return CELLS[idx]; },
        get message() { return message; },
        guess(ch) {
            if (over) return false;
            const cur = CELLS[idx];
            const ok = ch === cur.ch;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Unlocked! That pen shape encodes "${cur.ch}".`; }
            else { message = `That geometric cell maps to "${cur.ch}".`; }
            if (idx + 1 >= CELLS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = CELLS[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 128 104');
            svg.setAttribute('width', '140'); svg.setAttribute('height', '114');
            svg.innerHTML = `
                <rect width="128" height="104" rx="12" fill="#291d16" stroke="#b45309" stroke-width="2"/>
                <path d="${cur.path}" fill="none" stroke="#fde68a" stroke-width="6" stroke-linecap="square" stroke-linejoin="miter"/>
                ${cur.dot ? '<circle cx="64" cy="52" r="7" fill="#fb923c"/>' : ''}`;
            const clue = document.createElement('div');
            clue.style.cssText = 'font-size:0.78rem;color:#fed7aa;text-align:center;';
            clue.textContent = mode === 'a' ? (cur.dot ? 'Grid 2 (J–R, dotted)' : 'Grid 1 (A–I) / X-grid (S–V)') : 'No grid hint';
            host.append(svg, clue);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = `Letter ${opt}`;
                b.addEventListener('click', () => { playTone?.(580, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'pigpen-cut',
    name: 'Pigpen Cipher',
    tagline: 'Crack classic geometric tic-tac-toe and X-grid substitution cipher marks.',
    games: { a: 'Grid Hint', b: 'Cipher Only' },
    how: [
        'Each letter borrows the borders of its cell in two tic-tac-toe grids (with or without a dot) or X-grids.',
        'An orange dot shifts A–I into J–R.',
        'Read all six engraved seals to decode the dispatch.',
    ],
    controls: 'Click the letter matching the engraved Pigpen geometric shape.',
    about: 'Inspired by the classic 18th-century Pigpen (Freemason) geometric substitution cipher.',
    create: createPigpenCut,
};
