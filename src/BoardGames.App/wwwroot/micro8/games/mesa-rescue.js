// Mesa Rescue (Atari 800XL, 1983 style) — 100% original hovercraft terrain lander (B-561).
export function createMesaRescue({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let x = 160, y = 36, vx = 0, vy = 0, fuel = 100, score = 0, over = false, active = false;
    const padX = 128, padW = 64, groundY = 172;
    let canvas = null, pen = null;
    let message = 'Press ↑ (or click CRT) to fire thrusters and touch down gently on the golden mesa pad!';

    function draw() {
        if (!pen) return;
        pen.fillStyle = '#140905'; pen.fillRect(0, 0, W, H);
        // Classic Atari warm sunset horizon bands
        pen.fillStyle = '#451a03'; pen.fillRect(0, 128, W, 24);
        pen.fillStyle = '#78350f'; pen.fillRect(0, 152, W, 48);
        pen.fillStyle = '#facc15'; pen.fillRect(padX, groundY, padW, 8);
        pen.fillStyle = '#38bdf8'; pen.fillRect(x - 10, y - 8, 20, 14);
        pen.fillStyle = '#fde68a'; pen.font = 'bold 11px ui-monospace,monospace';
        pen.fillText(`FUEL ${Math.max(0, Math.round(fuel))}  VY ${Math.round(vy)}`, 12, 18);
    }

    function thrust(dx, dy, playBeep) {
        if (over || fuel <= 0) return;
        active = true;
        vx += dx; vy += dy; fuel = Math.max(0, fuel - 4);
        playBeep?.(190, 0.05, 'sawtooth');
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Landed' : `Fuel ${Math.round(fuel)}`; },
        get over() { return over; },
        get message() { return message; },
        thrust,
        key(k, playBeep) {
            if (k === 'ArrowUp' || k === ' ') thrust(0, -26, playBeep);
            if (k === 'ArrowLeft') thrust(-16, 0, playBeep);
            if (k === 'ArrowRight') thrust(16, 0, playBeep);
        },
        step(dt) {
            if (over || !active) return;
            vx += (mode === 'b' ? 8 : 0) * dt;
            vy += 42 * dt;
            x = Math.max(12, Math.min(W - 12, x + vx * dt));
            y += vy * dt;
            if (y + 6 >= groundY) {
                over = true;
                const onPad = x >= padX && x <= padX + padW;
                if (onPad && Math.abs(vy) < 62) {
                    score = Math.round(250 + fuel * 3);
                    message = `Smooth touchdown! Score ${score}.`;
                } else {
                    message = onPad ? `Too hard (${Math.round(vy)} m/s)!` : 'Missed the golden mesa pad!';
                }
            }
        },
        draw,
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = W; canvas.height = H;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                const tx = ((e.clientX - box.left) / box.width) * W;
                thrust(tx < x - 20 ? -16 : tx > x + 20 ? 16 : 0, -26, playBeep);
            });
            host.appendChild(canvas); draw();
        },
    };
}

export const GAME = {
    id: 'mesa-rescue',
    system: 'atari800xl',
    name: 'Mesa Rescue',
    tagline: 'Atari 800XL style: feather your retro thrusters onto a golden sunset canyon pad.',
    games: { a: 'Calm Dusk', b: 'Crosswind' },
    how: [
        'Tap ↑ / Space to slow descent, ← / → to center above the golden landing pad.',
        'Land softly (VY under 62) with spare fuel for maximum bonus score.',
        'Original open-source game crafted for the 1983 Atari 800XL exhibit.',
    ],
    controls: 'Arrow keys / Space or tap CRT to fire maneuvering thrusters.',
    about: '100% original open-source tribute to 1983 Atari 8-bit physics landers.',
    create: createMesaRescue,
};
