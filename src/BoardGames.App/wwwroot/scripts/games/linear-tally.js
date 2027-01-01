// Linear B Palace Tally (linear-tally) — c. 1400 BCE Mycenaean clay accounting tablets (B-073).
const TALLIES = [
    { name: 'Units Only', bars: 0, dots: 0, units: 4, value: 4, options: [3, 4, 6, 14] },
    { name: 'One Ten + Three', bars: 1, dots: 0, units: 3, value: 13, options: [12, 13, 23, 31] },
    { name: 'Hundred Circle', bars: 0, dots: 1, units: 2, value: 102, options: [12, 21, 102, 120] },
    { name: 'Palace Oil Jars', bars: 2, dots: 1, units: 1, value: 121, options: [112, 121, 211, 130] },
    { name: 'Bronze Tripods', bars: 3, dots: 0, units: 5, value: 35, options: [25, 35, 53, 305] },
];

export function createLinearTally({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Read the Mycenaean Linear B accounting tally (○=100, —=10, |=1).';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Tallied' : `Tablet ${idx + 1}/${TALLIES.length}`; },
        get over() { return over; },
        get current() { return TALLIES[idx]; },
        get message() { return message; },
        guess(num) {
            if (over) return false;
            const cur = TALLIES[idx];
            const ok = Number(num) === cur.value;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Exact tally! ${cur.name} = ${cur.value}.`; }
            else { message = `That Linear B clay tally equals ${cur.value}.`; }
            if (idx + 1 >= TALLIES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = TALLIES[idx];
            const parts = [
                ...Array.from({ length: cur.dots }, () => '○'),
                ...Array.from({ length: cur.bars }, () => '—'),
                ...Array.from({ length: cur.units }, () => '|'),
            ];
            const clay = document.createElement('div');
            clay.style.cssText = 'padding:1rem 1.4rem;border-radius:12px;background:#7c5b43;border:2px solid #d6b189;color:#fef3c7;font:700 2rem ui-monospace,monospace;letter-spacing:0.18em;text-align:center;';
            clay.textContent = parts.join(' ');
            const hint = document.createElement('div');
            hint.style.cssText = 'font-size:0.8rem;color:#fed7aa;text-align:center;';
            hint.textContent = mode === 'a' ? `${cur.name} · ○=100  —=10  |=1` : 'Sum the Knossos palace inventory marks';
            host.append(clay, hint);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = String(opt);
                b.addEventListener('click', () => { playTone?.(510, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'linear-tally',
    name: 'Linear B Tally',
    tagline: 'Count Mycenaean clay palace inventory marks (○=100, —=10, |=1).',
    games: { a: 'Legend Hint', b: 'Scribe Audit' },
    how: [
        'Linear B tablets recorded grain, oil, and tripods across Bronze Age palaces.',
        'Each circle stands for 100, each horizontal stroke for 10, and each vertical mark for 1.',
        'Add all marks accurately across five Knossos & Pylos tablets.',
    ],
    controls: 'Click the Arabic total matching the clay tally marks.',
    about: 'Inspired by c. 1400 BCE Mycenaean Linear B tablets deciphered by Michael Ventris (1952).',
    create: createLinearTally,
};
