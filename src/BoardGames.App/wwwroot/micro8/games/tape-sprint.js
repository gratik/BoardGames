// Tape Sprint (Amstrad CPC 464, 1984 style) — GT65 cassette load-time timing mini-game (B-568).
export function createTapeSprint({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let needle = 0, dir = 1, score = 0, block = 1, over = false, misses = 0;
    const totalBlocks = mode === 'b' ? 7 : 5;
    let zoneStart = 0.42, zoneW = mode === 'b' ? 0.16 : 0.22;
    let pen = null;
    let message = 'Press Space or tap CRT when the green tape head sweeps across the bright sync zone!';
    function draw() {
        if (!pen) return;
        // Classic GT65 green phosphor background
        pen.fillStyle = '#04140a';
        pen.fillRect(0, 0, W, H);
        // Cassette border stripes
        for (let y = 0; y < H; y += 12) {
            pen.fillStyle = (y / 12 + block) % 2 === 0 ? 'rgba(34, 197, 94, 0.10)' : 'rgba(74, 222, 128, 0.04)';
            pen.fillRect(0, y, W, 6);
        }
        // Dual tape reels
        for (const cx of [105, 215]) {
            pen.strokeStyle = '#22c55e';
            pen.lineWidth = 3;
            pen.beginPath(); pen.arc(cx, 66, 26, 0, Math.PI * 2); pen.stroke();
            const ang = needle * Math.PI * 2;
            pen.beginPath();
            pen.moveTo(cx + Math.cos(ang) * 18, 66 + Math.sin(ang) * 18);
            pen.lineTo(cx - Math.cos(ang) * 18, 66 - Math.sin(ang) * 18);
            pen.stroke();
            pen.fillStyle = '#4ade80';
            pen.beginPath(); pen.arc(cx, 66, 6, 0, Math.PI * 2); pen.fill();
        }
        // Sync timing bar
        const bx = 36, bw = 248, by = 128;
        pen.strokeStyle = '#22c55e';
        pen.lineWidth = 2;
        pen.strokeRect(bx, by, bw, 22);
        pen.fillStyle = '#4ade80';
        pen.fillRect(bx + zoneStart * bw, by + 2, zoneW * bw, 18);
        // Sweeping tape head marker
        const nx = bx + needle * bw;
        pen.fillStyle = '#fef08a';
        pen.fillRect(nx - 3, by - 6, 6, 34);
        pen.fillStyle = '#4ade80';
        pen.font = 'bold 11px monospace';
        pen.fillText(`RUN""  BLOCK ${block}/${totalBlocks}`, 22, 24);
        pen.fillText(`SCORE ${score}   ERR ${misses}/3`, 22, 180);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Loaded' : `Blk ${block}/${totalBlocks}`; },
        get over() { return over; },
        get message() { return message; },
        lock(playBeep) {
            if (over) return false;
            const hit = needle >= zoneStart && needle <= zoneStart + zoneW;
            if (hit) {
                score += 150;
                playBeep?.(720, 0.08);
                if (block >= totalBlocks) {
                    over = true;
                    message = `Tape loaded cleanly! Total ${score} pts.`;
                } else {
                    block += 1;
                    zoneStart = 0.14 + ((block * 31) % 56) / 100;
                    message = `Block ${block - 1} synced! Ready for block ${block}.`;
                }
            } else {
                misses += 1;
                playBeep?.(170, 0.16);
                message = `Read Error! (${misses}/3)`;
                if (misses >= 3) {
                    over = true;
                    message = `Tape Read Fail! Synced ${block - 1} blocks (${score} pts).`;
                }
            }
            draw();
            return hit;
        },
        key(k, playBeep) {
            if (k === ' ' || k === 'Enter') this.lock(playBeep);
        },
        step(dt) {
            if (over) return;
            const spd = (mode === 'b' ? 1.15 : 0.78) + block * 0.1;
            needle += dir * spd * dt;
            if (needle >= 1) { needle = 1; dir = -1; }
            if (needle <= 0) { needle = 0; dir = 1; }
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', () => this.lock());
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'tape-sprint', system: 'amstrad', name: 'Tape Sprint',
    tagline: 'Amstrad CPC 464 style: lock the sweeping tape head across bright green sync blocks.',
    games: { a: '5 Blocks', b: '7 Fast' },
    how: ['Watch the yellow tape head sweep across the GT65 phosphor bar.', 'Press Space or tap when it enters the bright green sync window.', 'Original open-source Amstrad CPC 464 museum game.'],
    controls: 'Space / Enter or tap the CRT screen.',
    about: '100% original open-source tribute to the Amstrad CPC 464 built-in cassette deck.',
    create: createTapeSprint,
};
