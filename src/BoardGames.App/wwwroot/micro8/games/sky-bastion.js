// Sky Bastion (Commodore 64, 1982 style) — 100% original scrolling defense turret (B-562).
export function createSkyBastion({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let shipY = 100, score = 0, over = false, spawnT = 0;
    let bolts = [];
    let drones = [{ x: 280, y: 60 }, { x: 310, y: 140 }];
    let canvas = null, pen = null;
    let message = 'Slide ↑/↓ and tap Space to intercept incoming cobalt scout drones!';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Breached' : `Wave ${1 + Math.floor(score / 300)}`; },
        get over() { return over; },
        get message() { return message; },
        fire(playBeep) {
            if (over) return;
            bolts.push({ x: 48, y: shipY });
            playBeep?.(640, 0.05, 'sawtooth');
        },
        key(k, playBeep) {
            if (k === 'ArrowUp') shipY = Math.max(20, shipY - 18);
            if (k === 'ArrowDown') shipY = Math.min(H - 20, shipY + 18);
            if (k === ' ') this.fire(playBeep);
        },
        step(dt, playBeep) {
            if (over) return;
            spawnT += dt;
            if (spawnT >= (mode === 'b' ? 0.9 : 1.35)) {
                spawnT = 0;
                drones.push({ x: W + 16, y: 24 + ((score * 23 + drones.length * 47) % (H - 48)) });
            }
            for (const b of bolts) b.x += 220 * dt;
            for (const d of drones) {
                d.x -= (mode === 'b' ? 78 : 54) * dt;
                if (d.x < 16) { over = true; message = `Bastion breached! Score ${score}.`; }
            }
            bolts = bolts.filter((b) => {
                let hit = false;
                drones = drones.filter((d) => {
                    if (!hit && Math.hypot(b.x - d.x, b.y - d.y) < 16) {
                        hit = true; score += 100; playBeep?.(880, 0.05, 'triangle'); return false;
                    }
                    return true;
                });
                return !hit && b.x < W + 12;
            });
        },
        draw() {
            if (!pen) return;
            // Classic C64 indigo-blue raster backdrop
            pen.fillStyle = '#312e81'; pen.fillRect(0, 0, W, H);
            pen.fillStyle = '#1e1b4b'; pen.fillRect(10, 10, W - 20, H - 20);
            pen.fillStyle = '#a5b4fc'; pen.fillRect(26, shipY - 10, 22, 20);
            pen.fillStyle = '#fde047';
            for (const b of bolts) pen.fillRect(b.x, b.y - 2, 12, 4);
            pen.fillStyle = '#f97316';
            for (const d of drones) { pen.beginPath(); pen.arc(d.x, d.y, 10, 0, Math.PI * 2); pen.fill(); }
        },
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = W; canvas.height = H;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                shipY = Math.max(20, Math.min(H - 20, ((e.clientY - box.top) / box.height) * H));
                this.fire(playBeep);
            });
            host.appendChild(canvas); this.draw();
        },
    };
}

export const GAME = {
    id: 'sky-bastion',
    system: 'c64',
    name: 'Sky Bastion',
    tagline: 'Commodore 64 style: defend the indigo raster horizon with sprite turret fire.',
    games: { a: 'Patrol Wave', b: 'Blitz Wave' },
    how: [
        'Use ↑ / ↓ arrows and Space (or tap anywhere on the CRT) to aim and fire bolts.',
        'Intercept incoming orange scout drones before they cross the left wall.',
        'Original open-source game crafted for the 1982 Commodore 64 museum exhibit.',
    ],
    controls: '↑ / ↓ arrows + Space, or tap CRT to aim & fire. V cycles 3D hardware camera; R resets.',
    about: '100% original open-source tribute to 1982 Commodore 64 horizontal sprite shooters.',
    create: createSkyBastion,
};
