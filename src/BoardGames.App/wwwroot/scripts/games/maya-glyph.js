// Maya Numeral Bars (maya-glyph) — c. 4th c. CE Classic Maya vigesimal dot-and-bar numerals (B-070).
const PUZZLES = [
    { value: 0, bars: 0, dots: 0, shell: true, options: [0, 1, 5, 10] },
    { value: 4, bars: 0, dots: 4, shell: false, options: [3, 4, 5, 6] },
    { value: 7, bars: 1, dots: 2, shell: false, options: [6, 7, 8, 9] },
    { value: 11, bars: 2, dots: 1, shell: false, options: [9, 10, 11, 12] },
    { value: 13, bars: 2, dots: 3, shell: false, options: [11, 12, 13, 14] },
    { value: 18, bars: 3, dots: 3, shell: false, options: [15, 17, 18, 19] },
];

export function createMayaGlyph({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Count dots (1), horizontal bars (5), and the cowrie shell (0).';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Tallied' : `Stela ${idx + 1}/${PUZZLES.length}`; },
        get over() { return over; },
        get current() { return PUZZLES[idx]; },
        get message() { return message; },
        guess(num) {
            if (over) return false;
            const cur = PUZZLES[idx];
            const ok = Number(num) === cur.value;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Exact tally! ${cur.bars} bar(s) + ${cur.dots} dot(s) = ${cur.value}.`; }
            else { message = `That Maya numeral equals ${cur.value}.`; }
            if (idx + 1 >= PUZZLES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = PUZZLES[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 180 120');
            svg.setAttribute('width', '180'); svg.setAttribute('height', '120');
            let body = '<rect x="18" y="8" width="144" height="104" rx="14" fill="#d6c6a5" stroke="#57534e" stroke-width="4"/>';
            if (cur.shell) {
                body += '<ellipse cx="90" cy="60" rx="36" ry="20" fill="#7c2d12" stroke="#292524" stroke-width="3"/>';
                body += '<path d="M58,60 Q90,42 122,60 M76,48 L76,72 M90,44 L90,76 M104,48 L104,72" stroke="#efe3c2" stroke-width="2.5" fill="none"/>';
            } else {
                const barBase = 96;
                for (let b = 0; b < cur.bars; b++) {
                    body += `<rect x="46" y="${barBase - b * 20 - 12}" width="88" height="12" rx="5" fill="#292524"/>`;
                }
                const dotY = barBase - cur.bars * 20 - 16;
                const startX = 90 - (cur.dots - 1) * 12;
                for (let d = 0; d < cur.dots; d++) {
                    body += `<circle cx="${startX + d * 24}" cy="${dotY}" r="7.5" fill="#292524"/>`;
                }
            }
            svg.innerHTML = body;
            const hint = document.createElement('div');
            hint.style.cssText = 'font-size:0.82rem;color:#cbd5e1;text-align:center;';
            hint.textContent = mode === 'a' ? 'Bar = 5 · Dot = 1 · Shell = 0' : 'Base-20 stone tally';
            host.append(svg, hint);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = String(opt);
                b.addEventListener('click', () => { playTone?.(480, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'maya-glyph',
    name: 'Maya Numerals',
    tagline: 'Decode Classic Maya vigesimal carved stone shell, dot, and bar numerals.',
    games: { a: 'Key Legend', b: 'Stone Only' },
    how: [
        'Each dot represents 1, each horizontal stone bar represents 5, and the oval shell represents zero.',
        'Add bars and dots from bottom to top to read each carved numeral.',
        'Decode all six Maya stone carvings accurately.',
    ],
    controls: 'Click the Arabic number matching the carved Maya numeral.',
    about: 'Celebrates the Classic Maya base-20 positional numeral system, one of history’s earliest zero notations.',
    create: createMayaGlyph,
};
