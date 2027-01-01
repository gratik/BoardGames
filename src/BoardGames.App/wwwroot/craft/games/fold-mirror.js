// Paper Fold Mirror (fold-mirror) — 19th-c. Froebel kindergarten symmetry cuts (#314).
const PATTERNS = [
    { name: 'Center Diamond', cut: 'Corner snip on folded center', punches: 1, options: [1, 2, 4, 3], answer: 1 },
    { name: 'Twin Eyes', cut: 'One hole through outer folded edge', punches: 2, options: [1, 2, 4, 6], answer: 2 },
    { name: 'Four Corners', cut: 'One hole inside folded quadrant', punches: 4, options: [2, 3, 4, 8], answer: 4 },
    { name: 'Snowflake Eight', cut: 'One hole after diagonal + quarter fold', punches: 8, options: [4, 6, 8, 12], answer: 8 },
    { name: 'Cross Ribbon', cut: 'Edge notch across both center creases', punches: 4, options: [2, 4, 5, 6], answer: 4 },
];

export function createFoldMirror({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let over = false;
    let message = 'Predict how many symmetrical holes appear when the folded sheet opens.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Fold ${idx + 1}/${PATTERNS.length}`; },
        get over() { return over; },
        get current() { return PATTERNS[idx]; },
        get message() { return message; },
        guess(count) {
            if (over) return false;
            const cur = PATTERNS[idx];
            const ok = count === cur.answer;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Exact! ${cur.name} unfolds to ${cur.answer} holes.`; }
            else { message = `${cur.name} unfolds to ${cur.answer} symmetrical cutouts.`; }
            if (idx + 1 >= PATTERNS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playSnap }) {
            host.innerHTML = '';
            const cur = PATTERNS[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 220 130');
            svg.setAttribute('width', '220'); svg.setAttribute('height', '130');
            svg.innerHTML = `
                <rect x="20" y="16" width="84" height="96" rx="4" fill="#fef3c7" stroke="#99f6e4" stroke-width="2" stroke-dasharray="4 3"/>
                <rect x="116" y="16" width="84" height="96" rx="4" fill="#0d9488" stroke="#ccfbf1" stroke-width="2"/>
                <line x1="158" y1="16" x2="158" y2="112" stroke="#ffffff" stroke-width="1.5" stroke-dasharray="3 3"/>
                <line x1="116" y1="64" x2="200" y2="64" stroke="#ffffff" stroke-width="1.5" stroke-dasharray="3 3"/>
                <circle cx="${cur.answer === 1 ? 158 : cur.answer === 2 ? 136 : 138}" cy="${cur.answer === 1 ? 64 : 40}" r="8" fill="#0d1413"/>
                <text x="62" y="68" text-anchor="middle" fill="#1c140c" font-family="ui-monospace,monospace" font-size="11" font-weight="700">FOLDED</text>`;
            const prompt = document.createElement('div');
            prompt.style.cssText = 'font-size:0.86rem;color:#ccfbf1;text-align:center;';
            prompt.textContent = `${cur.name}: ${cur.cut}`;
            const grid = document.createElement('div');
            grid.className = 'cr-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'cr-btn';
                b.textContent = `${opt} hole${opt === 1 ? '' : 's'}`;
                b.disabled = over;
                b.addEventListener('click', () => { playSnap?.(660, 0.05); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.append(svg, prompt, grid);
        },
    };
}

export const GAME = {
    id: 'fold-mirror',
    name: 'Paper Fold Mirror',
    tagline: 'Count how many symmetrical cutouts appear when a folded square unfolds.',
    games: { a: 'Visual Guide', b: 'Bonus Points' },
    how: [
        'Inspect the folded crease lines and dark punch position on the right square.',
        'Each crease doubles the cutout across the axis of reflection.',
        'Select the exact number of holes visible once the sheet lies flat.',
    ],
    controls: 'Click an answer button to unfold and advance through all 5 patterns.',
    about: 'Inspired by 19th-century Friedrich Froebel kindergarten paper-folding gifts.',
    create: createFoldMirror,
};
