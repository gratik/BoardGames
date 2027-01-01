// Pentomino Tray (pentomino-pack) — 1953 Solomon Golomb twelve-piece tray packing (#313).
const PRESETS = [
    { name: 'L-Tray (5)', cells: [0, 1, 2, 5, 10] },
    { name: 'T-Tray (5)', cells: [0, 1, 2, 6, 11] },
    { name: 'P-Tray (5)', cells: [1, 2, 6, 7, 11] },
    { name: 'Plus-Tray (5)', cells: [1, 5, 6, 7, 11] },
];

export function createPentominoPack({ mode = 'a' } = {}) {
    const size = 5;
    let level = 0;
    let filled = new Set();
    let score = 0;
    let over = false;
    let message = `Stamp exactly 5 connected squares matching the ${PRESETS[0].name} silhouette.`;

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Tray ${level + 1}/${PRESETS.length}`; },
        get over() { return over; },
        get filled() { return [...filled]; },
        get target() { return PRESETS[level].cells; },
        get message() { return message; },
        toggle(idx) {
            if (over || idx < 0 || idx >= size * size) return;
            if (filled.has(idx)) filled.delete(idx);
            else if (filled.size < 5) filled.add(idx);
            const target = PRESETS[level].cells;
            const match = filled.size === 5 && target.every((c) => filled.has(c));
            if (match) {
                score += mode === 'b' ? 200 : 150;
                if (level + 1 >= PRESETS.length) {
                    over = true;
                    message = `All trays packed cleanly! Final score ${score}.`;
                } else {
                    const prev = PRESETS[level].name;
                    level++;
                    filled = new Set();
                    message = `${prev} solved! Next: ${PRESETS[level].name}.`;
                }
            } else {
                message = `${filled.size}/5 squares placed for ${PRESETS[level].name}.`;
            }
        },
        mount(host, { redraw, playSnap }) {
            host.innerHTML = '';
            const target = new Set(PRESETS[level].cells);
            const title = document.createElement('div');
            title.style.cssText = 'font-family:ui-monospace,monospace;color:#99f6e4;font-size:0.88rem;font-weight:700;';
            title.textContent = `Target shape: ${PRESETS[level].name}`;
            const grid = document.createElement('div');
            grid.className = 'cr-grid';
            grid.style.gridTemplateColumns = `repeat(${size}, 48px)`;
            for (let i = 0; i < size * size; i++) {
                const btn = document.createElement('button');
                btn.type = 'button';
                const on = filled.has(i);
                const hint = mode === 'a' && target.has(i) && !on;
                btn.className = `cr-tile${on ? ' is-filled' : ''}`;
                if (hint) btn.style.border = '2px dashed #5eead4';
                btn.textContent = on ? '■' : hint ? '·' : '';
                btn.addEventListener('click', () => { playSnap?.(on ? 420 : 620, 0.04); this.toggle(i); redraw(); });
                grid.appendChild(btn);
            }
            host.append(title, grid);
        },
    };
}

export const GAME = {
    id: 'pentomino-pack',
    name: 'Pentomino Tray',
    tagline: 'Match classic 5-square polyominoes inside a birch peg tray.',
    games: { a: 'Ghost Guide', b: 'Memory Pack' },
    how: [
        'Each level asks for one classic named 5-square pentomino (L, T, P, or Plus).',
        'Click squares on the 5×5 tray to place or lift wooden blocks (max 5 at a time).',
        'Memory Pack hides the dashed outline so you build solely from the letter name.',
    ],
    controls: 'Click tray squares to toggle blocks, or press Reset to restart.',
    about: 'Inspired by Solomon Golomb’s 1953 polyomino geometry problems.',
    create: createPentominoPack,
};
