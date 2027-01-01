// Canyon Glider (Oric Atmos, 1984 style) — 100% original rhythmic cavern gap flyer (B-547).
export function createCanyonGlider({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let y = H / 2, vy = 0, score = 0, over = false, started = false, wallX = 240, gapY = 96;
    let canvas = null, pen = null;
    let message = 'Tap Space or ↑ (or click CRT) to launch through the glowing crimson cave gates!';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Grounded' : `Gates ${Math.floor(score / 100)}`; },
        get over() { return over; },
        get message() { return message; },
        flap(playBeep) { if (!over) { started = true; vy = -125; playBeep?.(560, 0.05, 'triangle'); } },
        key(k, playBeep) { if (k === ' ' || k === 'ArrowUp') this.flap(playBeep); },
        step(dt) {
            if (over || !started) return;
            vy += (mode === 'b' ? 280 : 220) * dt;
            y += vy * dt;
            wallX -= (mode === 'b' ? 112 : 82) * dt;
            const gapH = mode === 'b' ? 58 : 72;
            if (wallX < 46 && wallX > 18 && (y < gapY - gapH / 2 || y > gapY + gapH / 2)) {
                over = true; message = `Wing clipped! Final score ${score}.`;
            }
            if (y < 6 || y > H - 6) { over = true; message = `Canyon wall! Final score ${score}.`; }
            if (wallX < -22) {
                wallX = W + 24;
                gapY = 58 + ((score * 41 + 73) % (H - 116));
                score += 100;
                message = `Gate cleared! Score ${score}.`;
            }
        },
        draw() {
            if (!pen) return;
            pen.fillStyle = '#0e0714'; pen.fillRect(0, 0, W, H);
            const gapH = mode === 'b' ? 58 : 72;
            pen.fillStyle = '#e11d48';
            pen.fillRect(wallX, 0, 20, Math.max(0, gapY - gapH / 2));
            pen.fillRect(wallX, gapY + gapH / 2, 20, H);
            pen.fillStyle = '#fbbf24';
            pen.beginPath(); pen.moveTo(46, y); pen.lineTo(24, y - 8); pen.lineTo(24, y + 8); pen.closePath(); pen.fill();
        },
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = W; canvas.height = H;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', () => this.flap(playBeep));
            host.appendChild(canvas); this.draw();
        },
    };
}

export const GAME = {
    id: 'canyon-glider',
    system: 'oric',
    name: 'Canyon Glider',
    tagline: 'Oric Atmos style: pulse through crimson stalactite gates on crisp serial-colour terrain.',
    games: { a: 'Wide Cave', b: 'Tight Rift' },
    how: [
        'Tap Space, ↑, or click the CRT screen to pulse your amber glider upward.',
        'Thread smoothly through each scrolling crimson pillar gap for +100 points.',
        'Original open-source game crafted for the 1984 Oric Atmos museum exhibit.',
    ],
    controls: 'Space / ↑ or click CRT to pulse lift. V cycles 3D hardware camera; R resets.',
    about: '100% original open-source tribute to 1984 Oric Atmos high-contrast arcade action.',
    create: createCanyonGlider,
};
