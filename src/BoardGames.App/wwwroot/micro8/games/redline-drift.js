// Redline Drift (Oric Atmos, 1984 style) — top-down angular checkpoint racer (B-548).
export function createRedlineDrift({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let cx = 160, cy = 160, gx = 160, gy = 40, score = 0, over = false, pen = null;
    let message = 'Steer the crimson racer into every glowing amber checkpoint!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#110715'; pen.fillRect(0, 0, W, H);
        pen.strokeStyle = '#334155'; pen.lineWidth = 4; pen.strokeRect(20, 20, W - 40, H - 40);
        pen.fillStyle = '#fbbf24'; pen.fillRect(gx - 12, gy - 12, 24, 24);
        pen.fillStyle = '#e11d48'; pen.fillRect(cx - 10, cy - 8, 20, 16);
    }
    function drive(dx, dy, playBeep) {
        if (over) return;
        cx = Math.max(28, Math.min(W - 28, cx + dx));
        cy = Math.max(28, Math.min(H - 28, cy + dy));
        if (Math.hypot(cx - gx, cy - gy) < 24) {
            score += mode === 'b' ? 150 : 100;
            gx = 48 + ((score * 53 + 29) % (W - 96)); gy = 44 + ((score * 37 + 19) % (H - 88));
            playBeep?.(600, 0.06); message = `Checkpoint hit! Score ${score}.`;
            if (score >= 500) { over = true; message = `Race finished! Score ${score}.`; }
        }
        draw();
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Flag' : `${score}/500`; },
        get over() { return over; }, get message() { return message; },
        drive,
        key(k, pb) { if (k === 'ArrowLeft') drive(-22, 0, pb); if (k === 'ArrowRight') drive(22, 0, pb); if (k === 'ArrowUp') drive(0, -22, pb); if (k === 'ArrowDown') drive(0, 22, pb); },
        draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); drive(Math.sign(((e.clientX - b.left) / b.width) * W - cx) * 24, Math.sign(((e.clientY - b.top) / b.height) * H - cy) * 24, playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'redline-drift', system: 'oric', name: 'Redline Drift',
    tagline: 'Oric Atmos style: sweep through glowing amber checkpoints on a crimson top-down circuit.',
    games: { a: 'Club Lap', b: 'Grand Prix' },
    how: ['Drive your crimson car using arrow keys or taps toward amber checkpoints.', 'Reach 500 points to take the chequered flag.', 'Original open-source Oric Atmos museum game.'],
    controls: 'Arrow keys or tap inside the track.',
    about: '100% original open-source tribute to 1984 Oric Atmos top-down racers.',
    create: createRedlineDrift,
};
