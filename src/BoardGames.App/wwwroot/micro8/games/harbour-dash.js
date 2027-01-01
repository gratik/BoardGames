// Harbour Dash (Amstrad CPC 464, 1984 style) — crane-stacking crate drop puzzle (B-569).
export function createHarbourDash({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let cx = 160, dir = 1, score = 0, stack = 0, over = false;
    let stackX = 160, stackW = mode === 'b' ? 76 : 92;
    const placed = [];
    let pen = null;
    let message = 'Release swinging dockyard crates squarely onto the green barge!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#04140a';
        pen.fillRect(0, 0, W, H);
        // Mode 1 horizon water lines
        pen.fillStyle = '#052e16';
        pen.fillRect(0, 174, W, 26);
        pen.strokeStyle = '#22c55e';
        pen.lineWidth = 1;
        for (let y = 178; y < H; y += 6) {
            pen.beginPath(); pen.moveTo(0, y); pen.lineTo(W, y); pen.stroke();
        }
        // Barge base
        pen.fillStyle = '#16a34a';
        pen.fillRect(92, 166, 136, 12);
        // Stacked crates
        for (let i = 0; i < placed.length; i++) {
            const p = placed[i];
            const py = 152 - i * 16;
            pen.fillStyle = i % 2 === 0 ? '#4ade80' : '#facc15';
            pen.fillRect(p.x - p.w / 2, py, p.w, 14);
            pen.strokeStyle = '#04140a';
            pen.strokeRect(p.x - p.w / 2, py, p.w, 14);
        }
        // Overhead gantry beam + swinging crate
        pen.fillStyle = '#22c55e';
        pen.fillRect(16, 18, W - 32, 6);
        pen.strokeStyle = '#86efac';
        pen.lineWidth = 2;
        pen.beginPath(); pen.moveTo(cx, 24); pen.lineTo(cx, 44); pen.stroke();
        pen.fillStyle = '#facc15';
        pen.fillRect(cx - stackW / 2, 44, stackW, 14);
        pen.fillStyle = '#4ade80';
        pen.font = 'bold 10px monospace';
        pen.fillText(`STACK ${stack}   SCORE ${score}`, 18, 13);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Toppled' : `Tier ${stack}`; },
        get over() { return over; },
        get message() { return message; },
        drop(playBeep) {
            if (over) return false;
            if (placed.length === 0) {
                placed.push({ x: cx, w: stackW });
                stackX = cx;
                stack = 1; score += 100;
                playBeep?.(520, 0.07);
                message = 'First crate moored! Stack straight on top.';
            } else {
                const overlapL = Math.max(cx - stackW / 2, stackX - stackW / 2);
                const overlapR = Math.min(cx + stackW / 2, stackX + stackW / 2);
                const ow = overlapR - overlapL;
                if (ow < 10) {
                    over = true;
                    playBeep?.(140, 0.22);
                    message = `Crate splashed! Stacked ${stack} tiers (${score} pts).`;
                    draw();
                    return false;
                }
                stackX = (overlapL + overlapR) / 2;
                stackW = Math.round(ow);
                placed.push({ x: stackX, w: stackW });
                stack += 1; score += 100;
                playBeep?.(480 + stack * 40, 0.07);
                message = `Tier ${stack} locked (${stackW}px wide)!`;
                if (placed.length >= 7) {
                    over = true; score += 250;
                    message = `Cargo ship fully loaded! Bonus +250 (${score} pts).`;
                }
            }
            draw();
            return true;
        },
        key(k, playBeep) {
            if (k === ' ' || k === 'Enter' || k === 'ArrowDown') this.drop(playBeep);
        },
        step(dt) {
            if (over) return;
            const spd = (mode === 'b' ? 128 : 92) + stack * 10;
            cx += dir * spd * dt;
            if (cx > W - 52) { cx = W - 52; dir = -1; }
            if (cx < 52) { cx = 52; dir = 1; }
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', () => this.drop());
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'harbour-dash', system: 'amstrad', name: 'Harbour Dash',
    tagline: 'Amstrad CPC 464 style: drop gantry cargo crates squarely onto the Mode-1 barge.',
    games: { a: 'Standard', b: 'Narrow Crane' },
    how: ['Watch the yellow gantry crate glide across the green GT65 monitor.', 'Press Space or tap to drop each crate squarely on the previous tier.', 'Reach 7 tiers to earn the +250 loading bonus.'],
    controls: 'Space / Enter / ↓ or tap the CRT.',
    about: '100% original open-source tribute to 1984 Amstrad CPC 464 Mode-1 dockyard games.',
    create: createHarbourDash,
};
