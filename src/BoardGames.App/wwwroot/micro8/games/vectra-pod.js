// Vectra Pod (BBC Micro Model B, 1981 style) — dual-axis thruster station pickup (B-546).
export function createVectraPod({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let x = 160, y = 100, tx = 240, ty = 64, score = 0, over = false, pen = null;
    let message = 'Guide your dual-axis vector pod to every glowing green beacon!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#04080a'; pen.fillRect(0, 0, W, H);
        pen.strokeStyle = '#dc2626'; pen.lineWidth = 1.5; pen.strokeRect(8, 8, W - 16, H - 16);
        pen.strokeStyle = '#4ade80'; pen.beginPath(); pen.arc(tx, ty, 11, 0, Math.PI * 2); pen.stroke();
        pen.strokeStyle = '#f8fafc'; pen.strokeRect(x - 8, y - 8, 16, 16);
    }
    function nudge(dx, dy, playBeep) {
        if (over) return;
        x = Math.max(20, Math.min(W - 20, x + dx));
        y = Math.max(20, Math.min(H - 20, y + dy));
        if (Math.hypot(x - tx, y - ty) < 20) {
            score += mode === 'b' ? 160 : 120;
            tx = 32 + ((score * 43 + 71) % (W - 64)); ty = 32 + ((score * 29 + 37) % (H - 64));
            playBeep?.(820, 0.06); message = `Beacon docked! Score ${score}.`;
            if (score >= 600) { over = true; message = `Docking shift complete! Score ${score}.`; }
        }
        draw();
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Dock'; },
        get roundLabel() { return over ? 'Done' : `${score}/600`; },
        get over() { return over; }, get message() { return message; },
        nudge,
        key(k, pb) { if (k === 'ArrowLeft') nudge(-20, 0, pb); if (k === 'ArrowRight') nudge(20, 0, pb); if (k === 'ArrowUp') nudge(0, -20, pb); if (k === 'ArrowDown') nudge(0, 20, pb); },
        draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); const gx = ((e.clientX - b.left) / b.width) * W; const gy = ((e.clientY - b.top) / b.height) * H; nudge(Math.sign(gx - x) * 20, Math.sign(gy - y) * 20, playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'vectra-pod', system: 'bbc', name: 'Vectra Pod',
    tagline: 'BBC Micro style: maneuver a wireframe thruster pod across low-gravity beacons.',
    games: { a: 'Standard', b: 'Bonus' },
    how: ['Use arrow keys or tap toward each green circular docking beacon.', 'Dock beacons until you reach 600 points.', 'Original open-source BBC Micro museum game.'],
    controls: 'Arrow keys or tap inside the red wireframe frame.',
    about: '100% original open-source tribute to 1981 BBC Micro vector docking demos.',
    create: createVectraPod,
};
