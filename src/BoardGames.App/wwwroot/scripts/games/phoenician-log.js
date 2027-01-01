// Phoenician Maritime Log (phoenician-log) — c. 1050 BCE Tyre & Byblos abjad letters (B-072).
const LETTERS = [
    { glyph: '𐤀', name: 'Aleph (Ox)', modern: 'A', options: ['Aleph (Ox)', 'Beth (House)', 'Daleth (Door)', 'Mem (Water)'] },
    { glyph: '𐤁', name: 'Beth (House)', modern: 'B', options: ['Aleph (Ox)', 'Beth (House)', 'Gimel (Camel)', 'Shin (Tooth)'] },
    { glyph: '𐤃', name: 'Daleth (Door)', modern: 'D', options: ['Beth (House)', 'Daleth (Door)', 'Lamed (Goad)', 'Resh (Head)'] },
    { glyph: '𐤌', name: 'Mem (Water)', modern: 'M', options: ['Aleph (Ox)', 'Mem (Water)', 'Shin (Tooth)', 'Resh (Head)'] },
    { glyph: '𐤓', name: 'Resh (Head)', modern: 'R', options: ['Daleth (Door)', 'Mem (Water)', 'Resh (Head)', 'Beth (House)'] },
    { glyph: '𐤔', name: 'Shin (Tooth)', modern: 'S / Sh', options: ['Shin (Tooth)', 'Aleph (Ox)', 'Beth (House)', 'Daleth (Door)'] },
];

export function createPhoenicianLog({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Trace Phoenician maritime trade-tablet letters back to their pictogram names.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Logged' : `Mark ${idx + 1}/${LETTERS.length}`; },
        get over() { return over; },
        get current() { return LETTERS[idx]; },
        get message() { return message; },
        guess(name) {
            if (over) return false;
            const cur = LETTERS[idx];
            const ok = name === cur.name;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Exact! ${cur.glyph} = ${cur.name} (→ modern ${cur.modern}).`; }
            else { message = `${cur.glyph} is ${cur.name}, ancestor of modern ${cur.modern}.`; }
            if (idx + 1 >= LETTERS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = LETTERS[idx];
            const tablet = document.createElement('div');
            tablet.style.cssText = 'display:grid;place-items:center;width:140px;height:110px;border-radius:12px;background:#3a2618;border:2px solid #b45309;font-size:3.2rem;color:#fde68a;';
            tablet.textContent = cur.glyph;
            const clue = document.createElement('div');
            clue.style.cssText = 'font-size:0.82rem;color:#cbd5e1;text-align:center;';
            clue.textContent = mode === 'a' ? `Ancestor of modern letter "${cur.modern}"` : 'Match the carved Phoenician abjad sign';
            host.append(tablet, clue);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playTone?.(520, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'phoenician-log',
    name: 'Phoenician Log',
    tagline: 'Read ancient Phoenician merchant abjad signs that evolved into our modern alphabet.',
    games: { a: 'Modern Hint', b: 'Abjad Only' },
    how: [
        'Phoenician merchants carried this compact 22-letter alphabet across the Mediterranean c. 1050 BCE.',
        'Each consonant name echoes the everyday shape it started as (Ox, House, Water, Door).',
        'Identify all six carved marks to complete the cargo manifest.',
    ],
    controls: 'Click the original Phoenician letter name matching the carved glyph.',
    about: 'Inspired by c. 1050 BCE Tyre and Byblos Phoenician inscriptions, ancestor of Greek and Latin script.',
    create: createPhoenicianLog,
};
