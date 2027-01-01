// Clash Match (ZX Spectrum 48K, 1982 style) — isometric room key collector (B-554).
export function createClashMatch({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let pairs = mode === 'b' ? [0, 1, 2, 0, 1, 2] : [0, 1, 0, 1];
    let picked = [], done = new Set(), score = 0, over = false, pen = null;
    const COLS = ['#ef4444', '#facc15', '#22c55e'];
    let message = 'Match every pair of ZX Spectrum bright attribute rooms!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#06b6d4'; pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#090e1c'; pen.fillRect(8, 8, W - 16, H - 16);
        const per = pairs.length / 2;
        pairs.forEach((v, i) => {
            const x = 32 + (i % per) * 86;
            const y = 38 + Math.floor(i / per) * 72;
            const show = done.has(i) || picked.includes(i);
            pen.fillStyle = show ? COLS[v] : '#334155';
            pen.fillRect(x, y, 68, 52);
        });
    }
    function flip(i, playBeep) {
        if (over || i < 0 || i >= pairs.length || done.has(i) || picked.includes(i)) return;
        picked.push(i); playBeep?.(600, 0.05);
        if (picked.length === 2) {
            const [a, b] = picked;
            if (pairs[a] === pairs[b]) { done.add(a); done.add(b); score += 150; message = 'Attribute pair matched!'; }
            else message = 'No match — try again!';
            picked = [];
            if (done.size === pairs.length) { over = true; message = `All rooms cleared! Score ${score}.`; }
        }
        draw();
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `${done.size / 2}/${pairs.length / 2} pairs`; },
        get over() { return over; }, get message() { return message; },
        flip, draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            const per = pairs.length / 2;
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); const col = Math.floor((((e.clientX - b.left) / b.width) * W - 32) / 86); const row = Math.floor((((e.clientY - b.top) / b.height) * H - 38) / 72); if (col >= 0 && col < per && row >= 0 && row < 2) flip(row * per + col, playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'clash-match', system: 'spectrum', name: 'Clash Match',
    tagline: 'ZX Spectrum style: reveal and pair matching bright 8-colour attribute room tiles.',
    games: { a: '2 Pairs', b: '3 Pairs' },
    how: ['Click grey room tiles to reveal their bright Spectrum colour.', 'Match every identical colour pair to finish.', 'Original open-source ZX Spectrum museum game.'],
    controls: 'Click room tiles inside the cyan CRT frame.',
    about: '100% original open-source tribute to 1982 ZX Spectrum colour-clash puzzles.',
    create: createClashMatch,
};
