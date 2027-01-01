// Braille Six-Dot Cell (braille-cell) — 1824 Louis Braille tactile raised-dot alphabet (B-055).
const CELLS = [
    { ch: 'A', dots: [1, 0, 0, 0, 0, 0], options: ['A', 'B', 'C', 'D'] },
    { ch: 'B', dots: [1, 1, 0, 0, 0, 0], options: ['A', 'B', 'L', 'K'] },
    { ch: 'C', dots: [1, 0, 0, 1, 0, 0], options: ['C', 'E', 'D', 'F'] },
    { ch: 'E', dots: [1, 0, 0, 0, 1, 0], options: ['E', 'I', 'C', 'H'] },
    { ch: 'L', dots: [1, 1, 1, 0, 0, 0], options: ['B', 'L', 'P', 'R'] },
    { ch: 'M', dots: [1, 0, 1, 1, 0, 0], options: ['M', 'N', 'O', 'U'] },
];

const ALPHABET = [
    ['A', '⠁'], ['B', '⠃'], ['C', '⠉'], ['D', '⠙'], ['E', '⠑'], ['F', '⠋'], ['G', '⠛'], ['H', '⠓'], ['I', '⠊'],
    ['J', '⠚'], ['K', '⠅'], ['L', '⠇'], ['M', '⠍'], ['N', '⠝'], ['O', '⠕'], ['P', '⠏'], ['Q', '⠟'], ['R', '⠗'],
    ['S', '⠎'], ['T', '⠞'], ['U', '⠥'], ['V', '⠧'], ['W', '⠺'], ['X', '⠭'], ['Y', '⠽'], ['Z', '⠵'],
];

export function createBrailleCell({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let chord = [0, 0, 0, 0, 0, 0];
    let over = false;
    let message = 'Read the raised six-dot Braille cell (columns 1–3 left, 4–6 right).';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Complete' : `Cell ${idx + 1}/${CELLS.length}`; },
        get over() { return over; },
        get current() { return CELLS[idx]; },
        get chord() { return [...chord]; },
        toggleDot(d) {
            if (over || d < 0 || d > 5) return;
            chord[d] = chord[d] ? 0 : 1;
            if (chord.every((v, i) => v === CELLS[idx].dots[i])) {
                chord = [0, 0, 0, 0, 0, 0];
                return this.guess(CELLS[idx].ch);
            }
            return false;
        },
        get message() { return message; },
        guess(ch) {
            if (over) return false;
            const cur = CELLS[idx];
            const ok = ch === cur.ch;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Correct! That raised cell reads "${cur.ch}".`; }
            else { message = `That pattern represents "${cur.ch}".`; }
            if (idx + 1 >= CELLS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = CELLS[idx];
            const board = document.createElement('div');
            board.className = 'sc-braille';
            // Render row-major for CSS 2-column grid: (1,4), (2,5), (3,6)
            for (const d of [0, 3, 1, 4, 2, 5]) {
                const dot = document.createElement('div');
                dot.className = `sc-dot${cur.dots[d] ? ' is-raised' : ''}`;
                board.appendChild(dot);
            }
            host.appendChild(board);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = `Letter ${opt}`;
                b.addEventListener('click', () => { playTone?.(620, 0.06); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
            const chordBar = document.createElement('div');
            chordBar.style.cssText = 'display:flex;gap:0.3rem;flex-wrap:wrap;justify-content:center;margin-top:0.3rem;';
            for (let d = 0; d < 6; d++) {
                const cb = document.createElement('button');
                cb.type = 'button'; cb.className = 'sc-btn';
                cb.style.cssText = `font-size:0.74rem;padding:0.25rem 0.5rem;${chord[d] ? 'background:#d97706;color:#111;' : ''}`;
                cb.textContent = `Dot ${d + 1}`;
                cb.setAttribute('aria-pressed', String(!!chord[d]));
                cb.addEventListener('click', () => { playTone?.(420 + d * 60, 0.05); this.toggleDot(d); redraw(); });
                chordBar.appendChild(cb);
            }
            host.appendChild(chordBar);
            const ref = document.createElement('details');
            ref.style.cssText = 'margin-top:0.5rem;font-size:0.78rem;color:#cbd5e1;max-width:340px;';
            const sum = document.createElement('summary');
            sum.textContent = 'Full A–Z Braille Reference';
            sum.style.cursor = 'pointer';
            const chart = document.createElement('div');
            chart.style.cssText = 'display:grid;grid-template-columns:repeat(6,1fr);gap:0.25rem;margin-top:0.4rem;text-align:center;';
            for (const [letter, glyph] of ALPHABET) {
                const cell = document.createElement('span');
                cell.style.cssText = 'padding:0.2rem;border-radius:4px;background:rgba(255,255,255,0.06);font-family:ui-monospace,monospace;';
                cell.textContent = `${letter} ${glyph}`;
                chart.appendChild(cell);
            }
            ref.append(sum, chart);
            host.appendChild(ref);
        },
    };
}

export const GAME = {
    id: 'braille-cell',
    name: 'Braille Cell',
    tagline: 'Decode classic six-dot raised tactile Braille letter cells.',
    games: { a: 'Standard Cell', b: 'Bonus Speed' },
    how: [
        'Each cell holds two columns of three tactile dot positions (1–3 left, 4–6 right).',
        'Glowing terracotta spheres show which dots are embossed above the card stock.',
        'Pick the matching Roman letter to advance through all six cells.',
    ],
    controls: 'Click a letter choice button below the raised dot cell.',
    about: 'Inspired by Louis Braille’s 1824 six-dot tactile reading system developed in Paris.',
    create: createBrailleCell,
};
