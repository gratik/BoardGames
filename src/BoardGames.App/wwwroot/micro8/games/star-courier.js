// Star Courier (BBC Micro Model B, 1981 style) — 100% original wireframe docking & asteroid dodge (B-542).
export function createStarCourier({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let shipX = W / 2, score = 0, sector = 1, over = false, spawnT = 0;
    let rocks = [{ x: 110, y: 24, r: 12 }, { x: 220, y: 58, r: 14 }];
    let canvas = null, pen = null;
    let message = 'Steer left/right through the wireframe courier corridor!';

    function resetRock(r) {
        r.y = -14;
        r.x = 24 + ((score * 37 + r.r * 29 + sector * 53) % (W - 48));
        r.r = 10 + (sector % 4) * 2;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Dist'; },
        get roundLabel() { return over ? 'Dock Lost' : `Sector ${sector}`; },
        get over() { return over; },
        get message() { return message; },
        steer(dx) { if (!over) shipX = Math.max(18, Math.min(W - 18, shipX + dx)); },
        key(k) {
            if (k === 'ArrowLeft') this.steer(-18);
            if (k === 'ArrowRight') this.steer(18);
        },
        step(dt, playBeep) {
            if (over) return;
            const speed = (mode === 'b' ? 92 : 66) + sector * 8;
            spawnT += dt;
            if (spawnT >= 0.35) { spawnT = 0; score += 10; sector = 1 + Math.floor(score / 150); }
            for (const r of rocks) {
                r.y += speed * dt;
                if (Math.hypot(r.x - shipX, r.y - (H - 26)) < r.r + 10) {
                    over = true;
                    message = `Hull grazed at Sector ${sector}! Distance ${score}.`;
                    playBeep?.(140, 0.25, 'sawtooth');
                }
                if (r.y > H + 16) resetRock(r);
            }
            if (rocks.length < 4 && score >= rocks.length * 60) rocks.push({ x: 60 + rocks.length * 60, y: -20, r: 12 });
        },
        draw() {
            if (!pen) return;
            pen.fillStyle = '#050808'; pen.fillRect(0, 0, W, H);
            // Crisp Mode-1 horizon & corridor vector rails
            pen.strokeStyle = '#dc2626'; pen.lineWidth = 2;
            pen.beginPath(); pen.moveTo(W / 2 - 20, 0); pen.lineTo(12, H); pen.moveTo(W / 2 + 20, 0); pen.lineTo(W - 12, H); pen.stroke();
            pen.strokeStyle = '#fef08a'; pen.lineWidth = 1.6;
            for (const r of rocks) {
                pen.beginPath();
                for (let i = 0; i < 6; i++) {
                    const a = (i * Math.PI) / 3;
                    const px = r.x + Math.cos(a) * r.r, py = r.y + Math.sin(a) * r.r;
                    i === 0 ? pen.moveTo(px, py) : pen.lineTo(px, py);
                }
                pen.closePath(); pen.stroke();
            }
            // Courier delta ship
            pen.strokeStyle = '#f8fafc'; pen.lineWidth = 2;
            pen.beginPath(); pen.moveTo(shipX, H - 38); pen.lineTo(shipX - 12, H - 16); pen.lineTo(shipX + 12, H - 16); pen.closePath(); pen.stroke();
        },
        mount(host) {
            canvas = document.createElement('canvas'); canvas.width = W; canvas.height = H;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                this.steer(e.clientX - box.left < box.width / 2 ? -24 : 24);
            });
            host.appendChild(canvas); this.draw();
        },
    };
}

export const GAME = {
    id: 'star-courier',
    system: 'bbc',
    name: 'Star Courier',
    tagline: 'BBC Micro style: dodge wireframe polygonal boulders along a deep-space courier corridor.',
    games: { a: 'Standard Lane', b: 'Express Run' },
    how: [
        'Use ← / → arrow keys (or tap left/right of the CRT) to slide your delta courier.',
        'Slip past the hollow yellow vector rocks as corridor speed climbs each sector.',
        'Original open-source game crafted for the 1981 BBC Micro Model B museum exhibit.',
    ],
    controls: '← / → keys or tap left/right side of screen. V cycles 3D hardware camera; R resets.',
    about: '100% original open-source tribute to 1981 BBC Micro crisp wireframe vector space flight.',
    create: createStarCourier,
};
