// Reef Patrol (Commodore 64, 1982 style) — sprite-layered submarine depth-charge runner (B-564).
export function createReefPatrol({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let x = 160, score = 0, over = false, hits = 0;
    let charge = null;
    let sub = { x: 40, y: 146, dir: 1, spd: mode === 'b' ? 92 : 68 };
    let pen = null;
    let message = 'Sail ←/→ above the indigo trench and press Space to drop depth charges!';
    function draw() {
        if (!pen) return;
        // Sky
        pen.fillStyle = '#312e81';
        pen.fillRect(0, 0, W, 56);
        pen.fillStyle = '#fde68a';
        pen.beginPath(); pen.arc(286, 32, 11, 0, Math.PI * 2); pen.fill();
        // Sea layers
        const sea = pen.createLinearGradient(0, 56, 0, H);
        sea.addColorStop(0, '#1d4ed8');
        sea.addColorStop(0.5, '#1e3a8a');
        sea.addColorStop(1, '#0f172a');
        pen.fillStyle = sea;
        pen.fillRect(0, 56, W, H - 56);
        // Sea floor reef silhouette
        pen.fillStyle = '#1e1b4b';
        pen.fillRect(0, 180, W, 20);
        for (let i = 0; i < 6; i++) {
            pen.fillRect(14 + i * 54, 168 + (i % 2) * 6, 26, 14);
        }
        // Destroyer hull on waterline
        pen.fillStyle = '#cbd5e1';
        pen.fillRect(x - 22, 46, 44, 12);
        pen.fillStyle = '#f8fafc';
        pen.fillRect(x - 10, 36, 16, 12);
        pen.fillStyle = '#ef4444';
        pen.fillRect(x + 2, 34, 4, 4);
        // Submarine sprite below
        pen.fillStyle = '#fbbf24';
        pen.fillRect(sub.x - 18, sub.y - 6, 36, 12);
        pen.fillStyle = '#fef3c7';
        pen.fillRect(sub.x - 6, sub.y - 12, 12, 6);
        // Depth charge
        if (charge) {
            pen.fillStyle = '#4ade80';
            pen.beginPath(); pen.arc(charge.x, charge.y, 5, 0, Math.PI * 2); pen.fill();
        }
        pen.fillStyle = '#a5b4fc';
        pen.font = 'bold 10px monospace';
        pen.fillText(`HITS ${hits}`, 12, 18);
        pen.fillText(`SCORE ${score}`, 196, 18);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Hits ${hits}`; },
        get over() { return over; },
        get message() { return message; },
        steer(dx) { if (!over) x = Math.max(28, Math.min(W - 28, x + dx)); draw(); },
        drop(playBeep) {
            if (over || charge) return;
            charge = { x, y: 60 };
            playBeep?.(260, 0.06);
        },
        key(k, playBeep) {
            if (k === 'ArrowLeft' || k === 'a') this.steer(-18);
            if (k === 'ArrowRight' || k === 'd') this.steer(18);
            if (k === ' ' || k === 'Enter' || k === 'ArrowDown') this.drop(playBeep);
        },
        step(dt, playBeep) {
            if (over) return;
            sub.x += sub.dir * sub.spd * dt;
            if (sub.x > W - 24) { sub.x = W - 24; sub.dir = -1; }
            if (sub.x < 24) { sub.x = 24; sub.dir = 1; }
            if (charge) {
                charge.y += 125 * dt;
                if (Math.hypot(charge.x - sub.x, charge.y - sub.y) < 20) {
                    hits += 1; score += 150;
                    charge = null;
                    sub.spd = Math.min(165, sub.spd + 10);
                    sub.y = 104 + ((hits * 23) % 58);
                    playBeep?.(600, 0.1);
                    message = `Direct hit! Submarine depth ${Math.round(sub.y)}m.`;
                } else if (charge.y > 180) {
                    charge = null;
                    message = 'Splash! Missed the target hull.';
                }
            }
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => {
                const b = c.getBoundingClientRect();
                const px = (e.clientX - b.left) / b.width * W;
                if (Math.abs(px - x) < 28) this.drop();
                else this.steer(px < x ? -22 : 22);
            });
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'reef-patrol', system: 'c64', name: 'Reef Patrol',
    tagline: 'Commodore 64 style: track a patrolling submarine and drop depth charges.',
    games: { a: 'Calm Sea', b: 'Night Run' },
    how: ['Steer ← / → above the indigo trench.', 'Press Space (or tap near your ship) to drop a depth charge.', 'Original open-source Commodore 64 museum game.'],
    controls: '← / → arrows, Space to drop, or tap ship/sides.',
    about: '100% original open-source tribute to 1982 Commodore 64 sprite ocean patrol games.',
    create: createReefPatrol,
};
