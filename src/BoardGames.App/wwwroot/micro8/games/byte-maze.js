// Byte Maze (ZX Spectrum 48K, 1982 style) — colour-clash corridor chaser (B-555).
export function createByteMaze({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let px = 40, py = 100, dx = 280, dy = 100, score = 0, over = false, pen = null;
    let message = 'Collect white bytes across the cyan corridor before the red bug catches up!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#06b6d4'; pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#090e1c'; pen.fillRect(8, 8, W - 16, H - 16);
        pen.fillStyle = '#facc15'; pen.fillRect(152, 92, 16, 16);
        pen.fillStyle = '#ef4444'; pen.fillRect(dx - 8, dy - 8, 16, 16);
        pen.fillStyle = '#f8fafc'; pen.fillRect(px - 8, py - 8, 16, 16);
    }
    function move(mx, my, playBeep) {
        if (over) return;
        px = Math.max(20, Math.min(W - 20, px + mx)); py = Math.max(20, Math.min(H - 20, py + my));
        if (Math.hypot(px - 160, py - 100) < 22) { score += mode === 'b' ? 150 : 100; playBeep?.(740, 0.05); message = `Byte grabbed! Score ${score}.`; px = 40; }
        draw();
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Bytes'; },
        get roundLabel() { return over ? 'Caught' : `Score ${score}`; },
        get over() { return over; }, get message() { return message; },
        move,
        key(k, pb) { if (k === 'ArrowLeft') move(-20, 0, pb); if (k === 'ArrowRight') move(20, 0, pb); if (k === 'ArrowUp') move(0, -20, pb); if (k === 'ArrowDown') move(0, 20, pb); },
        step(dt) {
            if (over) return;
            dx += Math.sign(px - dx) * (mode === 'b' ? 56 : 36) * dt;
            dy += Math.sign(py - dy) * (mode === 'b' ? 56 : 36) * dt;
            if (Math.hypot(px - dx, py - dy) < 16) { over = true; message = `Bug caught you! Score ${score}.`; }
        },
        draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); move(Math.sign(((e.clientX - b.left) / b.width) * W - px) * 20, Math.sign(((e.clientY - b.top) / b.height) * H - py) * 20, playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'byte-maze', system: 'spectrum', name: 'Byte Maze',
    tagline: 'ZX Spectrum style: snag yellow data bytes inside the cyan corridor while dodging red bugs.',
    games: { a: 'Slow Bug', b: 'Fast Bug' },
    how: ['Dash to the center yellow byte while staying clear of the red bug.', 'Each byte resets your start spot and scores points.', 'Original open-source ZX Spectrum museum game.'],
    controls: 'Arrow keys or tap inside the CRT.',
    about: '100% original open-source tribute to 1982 ZX Spectrum corridor chasers.',
    create: createByteMaze,
};
