// Spire Jump (Oric Atmos, 1984 style) — vertical stepping-platform climb (B-551).
export function createSpireJump({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let step = 0, score = 0, over = false, pen = null;
    const total = mode === 'b' ? 8 : 6;
    let message = 'Leap left/right onto each glowing amber spire ledge to reach the summit!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#0d0614'; pen.fillRect(0, 0, W, H);
        for (let i = 0; i < total; i++) {
            const lx = (i % 2 === 0) ? 74 : 186;
            const ly = 168 - (i - step) * 24;
            if (ly < 8 || ly > 188) continue;
            pen.fillStyle = i === step ? '#e11d48' : '#fbbf24';
            pen.fillRect(lx, ly, 60, 10);
        }
        pen.fillStyle = '#f8fafc'; pen.fillRect((step % 2 === 0) ? 96 : 208, 154, 14, 14);
    }
    function hop(side, playBeep) {
        if (over) return false;
        const need = ((step + 1) % 2 === 0) ? 'left' : 'right';
        if (side === need) {
            step++; score += 100; playBeep?.(520 + step * 50, 0.06);
            if (step >= total - 1) { over = true; score += 200; message = `Summit reached! Score ${score}.`; }
            else message = `Ledge ${step + 1}/${total}!`;
        } else {
            over = true; message = `Slipped off at ledge ${step + 1}!`;
        }
        draw(); return !over || step >= total - 1;
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Height'; },
        get roundLabel() { return over ? 'Done' : `${step + 1}/${total}`; },
        get over() { return over; }, get message() { return message; },
        hop, key(k, pb) { if (k === 'ArrowLeft') hop('left', pb); if (k === 'ArrowRight') hop('right', pb); }, draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); hop(e.clientX - b.left < b.width / 2 ? 'left' : 'right', playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'spire-jump', system: 'oric', name: 'Spire Jump',
    tagline: 'Oric Atmos style: alternate crisp left/right hops up a glowing amber spire.',
    games: { a: '6 Ledges', b: '8 Ledges' },
    how: ['Press ← or → (or tap screen halves) matching the next ledge side.', 'Reach the top ledge without slipping for a +200 summit bonus.', 'Original open-source Oric Atmos museum game.'],
    controls: '← / → arrows or tap left/right side of screen.',
    about: '100% original open-source tribute to 1984 Oric Atmos vertical climbers.',
    create: createSpireJump,
};
