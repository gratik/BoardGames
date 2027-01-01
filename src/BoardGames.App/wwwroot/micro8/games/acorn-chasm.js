// Acorn Chasm (BBC Micro Model B, 1981 style) — side-scrolling cavern lander with fuel pods (B-543).
export function createAcornChasm({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let x = 56, y = 96, fuel = 100, score = 0, over = false, podX = 240, podY = 90;
    let pen = null;
    let message = 'Steer ↑/↓ through the rocky chasm and scoop golden fuel pods!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#050708'; pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#7f1d1d'; pen.fillRect(0, 0, W, 24); pen.fillRect(0, H - 24, W, 24);
        pen.fillStyle = '#facc15'; pen.fillRect(podX - 8, podY - 8, 16, 16);
        pen.fillStyle = '#f8fafc'; pen.fillRect(x - 10, y - 6, 20, 12);
        pen.fillStyle = '#4ade80'; pen.fillRect(10, 8, Math.max(0, fuel), 6);
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Empty' : `Fuel ${Math.round(fuel)}`; },
        get over() { return over; }, get message() { return message; },
        steer(dy) { if (!over) y = Math.max(30, Math.min(H - 30, y + dy)); },
        key(k) { if (k === 'ArrowUp') this.steer(-16); if (k === 'ArrowDown') this.steer(16); },
        step(dt, playBeep) {
            if (over) return;
            fuel -= (mode === 'b' ? 5.5 : 3.2) * dt;
            podX -= (mode === 'b' ? 105 : 78) * dt;
            if (Math.hypot(podX - x, podY - y) < 22) {
                score += 120; fuel = Math.min(100, fuel + 24);
                podX = W + 20; podY = 44 + ((score * 37) % (H - 88));
                playBeep?.(660, 0.06); message = `Fuel pod grabbed! Score ${score}.`;
            } else if (podX < -16) { podX = W + 20; podY = 44 + ((score * 29 + 51) % (H - 88)); }
            if (fuel <= 0) { over = true; message = `Out of fuel! Score ${score}.`; }
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); this.steer(e.clientY - b.top < b.height / 2 ? -22 : 22); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'acorn-chasm', system: 'bbc', name: 'Acorn Chasm',
    tagline: 'BBC Micro style: skim through the crimson chasm collecting golden fuel pods.',
    games: { a: 'Steady Cruise', b: 'Low Fuel' },
    how: ['Use ↑ / ↓ (or tap upper/lower CRT) to align with golden pods.', 'Each pod refills your green fuel bar and awards +120.', 'Original open-source BBC Micro museum game.'],
    controls: '↑ / ↓ arrows or tap screen halves.',
    about: '100% original open-source tribute to 1981 BBC Micro cavern flight games.',
    create: createAcornChasm,
};
