// Greek Attic Numerals (attic-num) — c. 5th c. BCE Acrophonic stone inscriptions (B-071).
const ITEMS = [
    { glyph: 'Π', value: 5, hint: 'Pente (five)', options: [1, 5, 10, 50] },
    { glyph: 'Δ', value: 10, hint: 'Deka (ten)', options: [5, 10, 50, 100] },
    { glyph: 'Η', value: 100, hint: 'Hekaton (hundred)', options: [10, 50, 100, 1000] },
    { glyph: 'Χ', value: 1000, hint: 'Khilioi (thousand)', options: [100, 500, 1000, 10000] },
    { glyph: 'ΔΠΙΙ', value: 17, hint: 'Deka + Pente + 2 strokes', options: [12, 16, 17, 22] },
    { glyph: 'ΗΔΔ', value: 120, hint: 'Hekaton + 2 × Deka', options: [102, 112, 120, 210] },
];

export function createAtticNum({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Translate carved Athenian Attic (acrophonic) marble numeral inscriptions.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Read' : `Stone ${idx + 1}/${ITEMS.length}`; },
        get over() { return over; },
        get current() { return ITEMS[idx]; },
        get message() { return message; },
        guess(num) {
            if (over) return false;
            const cur = ITEMS[idx];
            const ok = Number(num) === cur.value;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Correct! ${cur.glyph} = ${cur.value}.`; }
            else { message = `${cur.glyph} equals ${cur.value} (${cur.hint}).`; }
            if (idx + 1 >= ITEMS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = ITEMS[idx];
            const stone = document.createElement('div');
            stone.className = 'sc-glyph';
            stone.style.cssText = 'letter-spacing:0.12em;font-family:Georgia,serif;';
            stone.textContent = cur.glyph;
            const clue = document.createElement('div');
            clue.style.cssText = 'font-size:0.82rem;color:#cbd5e1;text-align:center;';
            clue.textContent = mode === 'a' ? cur.hint : 'Acrophonic inscription (Ι=1, Π=5, Δ=10, Η=100, Χ=1000)';
            host.append(stone, clue);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = String(opt);
                b.addEventListener('click', () => { playTone?.(540, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'attic-num',
    name: 'Attic Numerals',
    tagline: 'Read Classical Athenian acrophonic stone numeral inscriptions (Π, Δ, Η, Χ).',
    games: { a: 'Etymology Hint', b: 'Stone Only' },
    how: [
        'Each Attic symbol borrows the first letter of its Greek word (Π=5, Δ=10, Η=100, Χ=1000).',
        'Read left to right and sum the carved marble values.',
        'Decode all six Athenian treasury stones accurately.',
    ],
    controls: 'Click the Arabic number matching the carved Greek Attic numeral.',
    about: 'Inspired by c. 5th-century BCE Athenian marble treasury and temple acrophonic inscriptions.',
    create: createAtticNum,
};
