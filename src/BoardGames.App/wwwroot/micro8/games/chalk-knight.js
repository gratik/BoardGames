// Chalk Knight (ZX Spectrum 48K, 1982 style) — 100% original bouncing geometric tile jumper (B-556).
export function createChalkKnight({ mode = 'a' } = {}) {
    const COLS = 6, ROWS = 4;
    let kx = 0, ky = 0, score = 0, over = false;
    let lit = new Set(['0,0']);
    let canvas = null, pen = null;
    let message = 'Leap like a chess knight to illuminate all 24 Spectrum tiles!';

    function draw() {
        if (!pen) return;
        const W = 320, H = 200, cw = 48, ch = 40, ox = 16, oy = 20;
        pen.fillStyle = '#06b6d4'; pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#090d1a'; pen.fillRect(8, 8, W - 16, H - 16);
        for (let r = 0; r < ROWS; r++) {
            for (let c = 0; c < COLS; c++) {
                const on = lit.has(`${c},${r}`);
                const legal = Math.abs(c - kx) * Math.abs(r - ky) === 2;
                pen.fillStyle = on ? '#facc15' : legal && mode === 'a' ? '#1e3a5f' : '#1e293b';
                pen.fillRect(ox + c * cw + 2, oy + r * ch + 2, cw - 4, ch - 4);
                if (c === kx && r === ky) {
                    pen.fillStyle = '#ef4444';
                    pen.beginPath(); pen.arc(ox + c * cw + cw / 2, oy + r * ch + ch / 2, 12, 0, Math.PI * 2); pen.fill();
                }
            }
        }
    }

    function jump(c, r, playBeep) {
        if (over) return false;
        if (c < 0 || c >= COLS || r < 0 || r >= ROWS) return false;
        if (Math.abs(c - kx) * Math.abs(r - ky) !== 2) return false;
        kx = c; ky = r;
        const key = `${c},${r}`;
        if (!lit.has(key)) { lit.add(key); score += 100; playBeep?.(720, 0.06); }
        else { playBeep?.(360, 0.04); }
        if (lit.size === COLS * ROWS) { over = true; score += 500; message = `Board glowing bright! Final score ${score}.`; }
        else message = `${lit.size}/${COLS * ROWS} tiles lit!`;
        draw();
        return true;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Complete' : `${lit.size}/${COLS * ROWS} lit`; },
        get over() { return over; },
        get message() { return message; },
        jump,
        draw,
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = 320; canvas.height = 200;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                const px = ((e.clientX - box.left) / box.width) * 320;
                const py = ((e.clientY - box.top) / box.height) * 200;
                jump(Math.floor((px - 16) / 48), Math.floor((py - 20) / 40), playBeep);
            });
            host.appendChild(canvas); draw();
        },
    };
}

export const GAME = {
    id: 'chalk-knight',
    system: 'spectrum',
    name: 'Chalk Knight',
    tagline: 'ZX Spectrum style: leap in L-shaped knight hops to light every bright attribute square.',
    games: { a: 'Show Legal Hops', b: 'Pure Memory' },
    how: [
        'Click any highlighted legal L-shaped knight destination (2×1 squares away).',
        'Light every single one of the 24 Spectrum tiles yellow for a +500 bonus.',
        'Original open-source game crafted for the 1982 ZX Spectrum 48K exhibit.',
    ],
    controls: 'Click valid knight-jump tiles directly inside the cyan CRT frame.',
    about: '100% original open-source tribute to 1982 ZX Spectrum bright grid puzzles.',
    create: createChalkKnight,
};
