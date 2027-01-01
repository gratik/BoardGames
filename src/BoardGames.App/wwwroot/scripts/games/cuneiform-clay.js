// Cuneiform Tablet (cuneiform-clay) — c. 3200 BCE Sumerian wedge-reed clay inscriptions (B-052).
const GLYPHS = [
    { glyph: '▲', label: 'Mountain (KUR)', clue: 'Three wedge peaks carved in wet river clay', options: ['Mountain (KUR)', 'Water (A)', 'Sky (AN)', 'Grain (SHE)'] },
    { glyph: '✶', label: 'Sky / Star (AN)', clue: 'Eight-ray star wedge marking heaven or deity', options: ['Sky / Star (AN)', 'House (E)', 'Sun (UTU)', 'Fish (KU)'] },
    { glyph: '≈', label: 'Water (A)', clue: 'Paired horizontal reed strokes denoting river flow', options: ['Water (A)', 'Bread (NINDA)', 'Mountain (KUR)', 'King (LUGAL)'] },
    { glyph: '⊞', label: 'Field / Plot (GAN)', clue: 'Cross-ruled canal lines bounding irrigated farmland', options: ['Field / Plot (GAN)', 'Water (A)', 'Sky / Star (AN)', 'reed (GI)'] },
    { glyph: '⟁', label: 'Sun / Day (UTU)', clue: 'Rising diamond wedge peeking above the eastern ridge', options: ['Sun / Day (UTU)', 'Night (GI6)', 'Wind (IM)', 'Mountain (KUR)'] },
];

export function createCuneiformClay({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let over = false;
    let message = 'Rotate the 3D clay tablet and match the carved Sumerian logogram.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Translated' : `Tablet ${idx + 1}/${GLYPHS.length}`; },
        get over() { return over; },
        get current() { return GLYPHS[idx]; },
        get message() { return message; },
        guess(label) {
            if (over) return false;
            const cur = GLYPHS[idx];
            const ok = label === cur.label;
            if (ok) { score += mode === 'b' ? 180 : 120; message = `Exact reading: ${cur.label}!`; }
            else { message = `That wedge reads ${cur.label}.`; }
            if (idx + 1 >= GLYPHS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = GLYPHS[idx];
            if (mode === 'a') {
                const clue = document.createElement('div');
                clue.style.cssText = 'font-size:0.84rem;color:#fed7aa;text-align:center;';
                clue.textContent = cur.clue;
                host.appendChild(clue);
            } else {
                const base60 = document.createElement('div');
                base60.style.cssText = 'font-size:0.78rem;color:#fde68a;text-align:center;font-family:ui-monospace,monospace;';
                base60.textContent = `Base-60 tally: ${(idx + 1)}×60 + ${(idx * 7) % 60} = ${(idx + 1) * 60 + ((idx * 7) % 60)}`;
                host.appendChild(base60);
            }
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playTone?.(540, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'cuneiform-clay',
    name: 'Cuneiform Tablet',
    tagline: 'Orbit a rotatable 3D Sumerian clay tablet and translate ancient wedge logograms.',
    games: { a: 'Scribe Hints', b: 'Scholar Read' },
    how: [
        'Inspect the carved symbol impressed across our rotatable 3D Uruk clay tablet.',
        'Scribe Hints displays a contextual note; Scholar Read tests pure visual recall.',
        'Pick the matching ancient Sumerian meaning across all five tablets.',
    ],
    controls: 'Click an answer button, right-drag or toggle Rotate to spin the tablet, V cycles views.',
    about: 'Inspired by c. 3200 BCE Sumerian wedge-reed clay tablets excavated at Uruk.',
    create: createCuneiformClay,
};
