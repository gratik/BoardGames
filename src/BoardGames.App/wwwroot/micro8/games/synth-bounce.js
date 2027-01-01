// Synth Bounce (Commodore 64, 1982 style) — 100% original arpeggio paddle orb splitter (B-566).
export function createSynthBounce({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let padX = 160, bx = 160, by = 120, vx = 92, vy = -104, score = 0, over = false;
    let blocks = Array.from({ length: 12 }, (_, i) => ({ x: 24 + (i % 6) * 46, y: 26 + Math.floor(i / 6) * 20, alive: true }));
    let canvas = null, pen = null;
    let message = 'Slide ←/→ (or tap CRT) to bounce the SID orb through glowing indigo blocks!';

    function draw() {
        if (!pen) return;
        pen.fillStyle = '#312e81'; pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#1e1b4b'; pen.fillRect(8, 8, W - 16, H - 16);
        blocks.forEach((b, i) => {
            if (!b.alive) return;
            pen.fillStyle = i < 6 ? '#f59e0b' : '#38bdf8';
            pen.fillRect(b.x, b.y, 40, 14);
        });
        pen.fillStyle = '#a5b4fc'; pen.fillRect(padX - 28, H - 24, 56, 8);
        pen.fillStyle = '#fde047'; pen.beginPath(); pen.arc(bx, by, 6, 0, Math.PI * 2); pen.fill();
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Blocks ${blocks.filter((b) => b.alive).length}`; },
        get over() { return over; },
        get message() { return message; },
        movePad(dx) { padX = Math.max(36, Math.min(W - 36, padX + dx)); },
        key(k) {
            if (k === 'ArrowLeft') this.movePad(-26);
            if (k === 'ArrowRight') this.movePad(26);
        },
        step(dt, playBeep) {
            if (over) return;
            const mul = mode === 'b' ? 1.25 : 1.0;
            bx += vx * mul * dt; by += vy * mul * dt;
            if (bx < 16 || bx > W - 16) vx *= -1;
            if (by < 16) vy *= -1;
            if (by > H - 28 && by < H - 16 && Math.abs(bx - padX) < 34) {
                vy = -Math.abs(vy);
                playBeep?.(392, 0.05, 'triangle');
            }
            for (const b of blocks) {
                if (b.alive && bx >= b.x && bx <= b.x + 40 && by >= b.y && by <= b.y + 14) {
                    b.alive = false; vy *= -1; score += 100;
                    playBeep?.(523 + (score % 400), 0.06, 'sawtooth');
                }
            }
            if (blocks.every((b) => !b.alive)) { over = true; score += 300; message = `All blocks cleared! Score ${score}.`; }
            if (by > H) { over = true; message = `Orb lost! Score ${score}.`; }
        },
        draw,
        mount(host) {
            canvas = document.createElement('canvas'); canvas.width = W; canvas.height = H;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                padX = Math.max(36, Math.min(W - 36, ((e.clientX - box.left) / box.width) * W));
            });
            host.appendChild(canvas); draw();
        },
    };
}

export const GAME = {
    id: 'synth-bounce',
    system: 'c64',
    name: 'Synth Bounce',
    tagline: 'Commodore 64 style: paddle-bounce an arpeggio orb through indigo raster blocks.',
    games: { a: 'Classic Pace', b: 'Turbo SID' },
    how: [
        'Use ← / → arrows or tap the CRT to slide your paddle under the yellow orb.',
        'Clear all 12 amber and cyan raster blocks for a +300 sweep bonus.',
        'Original open-source game crafted for the 1982 Commodore 64 exhibit.',
    ],
    controls: '← / → arrows or tap anywhere across the CRT bottom.',
    about: '100% original open-source tribute to 1982 Commodore 64 SID paddle arcades.',
    create: createSynthBounce,
};
