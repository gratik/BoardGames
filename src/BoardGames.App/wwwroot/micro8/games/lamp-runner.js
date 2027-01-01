// Lamp Runner (ZX Spectrum 48K, 1982 style) — 100% original 8-colour attribute-cell collector (B-552).
export function createLampRunner({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let px = 160, py = 160, score = 0, over = false;
    let lamps = [{ x: 68, y: 80 }, { x: 248, y: 64 }, { x: 160, y: 40 }];
    let patroller = { x: 40, y: 112, vx: mode === 'b' ? 128 : 88 };
    let canvas = null, pen = null;
    let message = 'Collect every flashing yellow lamp while dodging the red patrol!';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Lamps ${lamps.length}`; },
        get over() { return over; },
        get message() { return message; },
        move(dx, dy) {
            if (over) return;
            px = Math.max(16, Math.min(W - 16, px + dx));
            py = Math.max(24, Math.min(H - 22, py + dy));
        },
        key(k) {
            if (k === 'ArrowLeft') this.move(-18, 0);
            if (k === 'ArrowRight') this.move(18, 0);
            if (k === 'ArrowUp') this.move(0, -18);
            if (k === 'ArrowDown') this.move(0, 18);
        },
        step(dt, playBeep) {
            if (over) return;
            patroller.x += patroller.vx * dt;
            if (patroller.x < 16 || patroller.x > W - 16) patroller.vx *= -1;
            if (Math.hypot(patroller.x - px, patroller.y - py) < 18) {
                over = true; message = `Caught by patrol! Score ${score}.`; playBeep?.(170, 0.22);
            }
            lamps = lamps.filter((l) => {
                if (Math.hypot(l.x - px, l.y - py) < 20) {
                    score += 100; playBeep?.(880, 0.06); return false;
                }
                return true;
            });
            if (lamps.length === 0) {
                score += 200;
                lamps = [{ x: 48, y: 48 }, { x: 268, y: 84 }, { x: 160, y: 148 }];
                message = `Cavern cleared! Next set lit · Score ${score}.`;
            }
        },
        draw() {
            if (!pen) return;
            // Classic Spectrum bright attribute-border frame
            pen.fillStyle = '#06b6d4'; pen.fillRect(0, 0, W, H);
            pen.fillStyle = '#081020'; pen.fillRect(10, 10, W - 20, H - 20);
            pen.fillStyle = '#1e293b';
            for (const gy of [56, 104, 152]) pen.fillRect(10, gy, W - 20, 6);
            pen.fillStyle = '#facc15';
            for (const l of lamps) pen.fillRect(l.x - 7, l.y - 7, 14, 14);
            pen.fillStyle = '#ef4444'; pen.fillRect(patroller.x - 9, patroller.y - 9, 18, 18);
            pen.fillStyle = '#22c55e'; pen.fillRect(px - 8, py - 8, 16, 16);
        },
        mount(host) {
            canvas = document.createElement('canvas'); canvas.width = W; canvas.height = H;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                const tx = ((e.clientX - box.left) / box.width) * W;
                const ty = ((e.clientY - box.top) / box.height) * H;
                this.move(tx < px ? -20 : 20, ty < py ? -20 : 20);
            });
            host.appendChild(canvas); this.draw();
        },
    };
}

export const GAME = {
    id: 'lamp-runner',
    system: 'spectrum',
    name: 'Lamp Runner',
    tagline: 'ZX Spectrum style: collect bright yellow lamps inside bold 8-colour attribute caverns.',
    games: { a: 'Steady Guard', b: 'Fast Patrol' },
    how: [
        'Use arrow keys (or tap toward your destination) to steer the bright green runner.',
        'Grab every yellow square lamp while steering clear of the red patrol block.',
        'Original open-source game crafted for the 1982 ZX Spectrum 48K museum exhibit.',
    ],
    controls: 'Arrow keys or tap inside the CRT frame. V cycles 3D hardware camera; R resets.',
    about: '100% original open-source tribute to 1982 ZX Spectrum crisp single-screen platformers.',
    create: createLampRunner,
};
