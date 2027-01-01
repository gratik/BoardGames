// Green Phosphor (Amstrad CPC 464, 1984 style) — GT65 monochrome radar sonar ping hunt (B-570).
export function createGreenPhosphor({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    const CX = 160, CY = 104, R = 74;
    let angle = 0, score = 0, found = 0, over = false;
    const targetCount = mode === 'b' ? 6 : 4;
    let target = makeTarget(1);
    let pen = null;
    let message = 'Spot the bright phosphor blip inside the GT65 radar ring and click/tap it!';
    function makeTarget(seed) {
        const a = (seed * 1.9 + 0.6) % (Math.PI * 2);
        const rad = 22 + ((seed * 17) % 40);
        return { x: CX + Math.cos(a) * rad, y: CY + Math.sin(a) * rad, alpha: 1 };
    }
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#031208';
        pen.fillRect(0, 0, W, H);
        // Concentric radar rings
        pen.strokeStyle = 'rgba(34, 197, 94, 0.55)';
        pen.lineWidth = 1.5;
        for (const r of [24, 49, R]) {
            pen.beginPath(); pen.arc(CX, CY, r, 0, Math.PI * 2); pen.stroke();
        }
        // Crosshairs
        pen.beginPath();
        pen.moveTo(CX - R, CY); pen.lineTo(CX + R, CY);
        pen.moveTo(CX, CY - R); pen.lineTo(CX, CY + R);
        pen.stroke();
        // Sweep line + soft wedge
        const sx = CX + Math.cos(angle) * R;
        const sy = CY + Math.sin(angle) * R;
        pen.fillStyle = 'rgba(74, 222, 128, 0.16)';
        pen.beginPath(); pen.moveTo(CX, CY); pen.arc(CX, CY, R, angle - 0.35, angle); pen.closePath(); pen.fill();
        pen.strokeStyle = '#86efac';
        pen.lineWidth = 2;
        pen.beginPath(); pen.moveTo(CX, CY); pen.lineTo(sx, sy); pen.stroke();
        // Contact blip
        pen.fillStyle = `rgba(187, 247, 208, ${Math.max(0.35, target.alpha)})`;
        pen.beginPath(); pen.arc(target.x, target.y, 7, 0, Math.PI * 2); pen.fill();
        pen.strokeStyle = '#4ade80';
        pen.strokeRect(target.x - 10, target.y - 10, 20, 20);
        pen.fillStyle = '#4ade80';
        pen.font = 'bold 10px monospace';
        pen.fillText(`GT65 RADAR   LOCK ${found}/${targetCount}`, 16, 16);
        pen.fillText(`SCORE ${score}`, 240, 16);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Cleared' : `${found}/${targetCount}`; },
        get over() { return over; },
        get message() { return message; },
        get currentTarget() { return { x: target.x, y: target.y }; },
        pingAt(px, py, playBeep) {
            if (over) return false;
            const d = Math.hypot(px - target.x, py - target.y);
            if (d <= 24) {
                found += 1; score += 150;
                playBeep?.(820, 0.08);
                if (found >= targetCount) {
                    over = true;
                    message = `All ${targetCount} contacts logged! Score ${score}.`;
                } else {
                    target = makeTarget(found + 1);
                    message = `Contact confirmed! ${targetCount - found} remaining.`;
                }
                draw();
                return true;
            }
            playBeep?.(200, 0.06);
            message = 'Open water — ping closer to the glowing radar blip.';
            draw();
            return false;
        },
        key(k, playBeep) {
            if (k === ' ' || k === 'Enter') this.pingAt(target.x, target.y, playBeep);
        },
        step(dt) {
            if (over) return;
            angle = (angle + dt * (mode === 'b' ? 2.4 : 1.5)) % (Math.PI * 2);
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => {
                const b = c.getBoundingClientRect();
                this.pingAt((e.clientX - b.left) / b.width * W, (e.clientY - b.top) / b.height * H);
            });
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'green-phosphor', system: 'amstrad', name: 'Green Phosphor',
    tagline: 'Amstrad CPC 464 style: lock onto sonar contacts across the GT65 radar screen.',
    games: { a: '4 Contacts', b: '6 Fast' },
    how: ['Watch the rotating green phosphor sweep highlight submerged contacts.', 'Click or tap directly on each glowing contact box to log it.', 'Press Space for quick keyboard lock during practice runs.'],
    controls: 'Click/tap contacts on the radar ring (or Space).',
    about: '100% original open-source tribute to the Amstrad CPC 464 GT65 green monochrome monitor.',
    create: createGreenPhosphor,
};
