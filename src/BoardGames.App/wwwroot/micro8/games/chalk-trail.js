// Chalk Trail (Amstrad CPC 464, 1984 style) — 100% original Mode-1 four-colour grid painter (B-567).
export function createChalkTrail({ mode = 'a' } = {}) {
    const COLS = 8, ROWS = 5, CW = 40, CH = 40;
    const W = COLS * CW, H = ROWS * CH;
    let px = 0, py = 0, score = 0, over = false;
    let painted = new Set(['0,0']);
    let chaser = { c: 7, r: 4, t: 0 };
    let canvas = null, pen = null;
    let message = 'Paint every crisp green phosphor tile before the magenta chaser tags you!';

    function stepPlayer(dc, dr, playBeep) {
        if (over) return;
        px = Math.max(0, Math.min(COLS - 1, px + dc));
        py = Math.max(0, Math.min(ROWS - 1, py + dr));
        const key = `${px},${py}`;
        if (!painted.has(key)) { painted.add(key); score += 50; playBeep?.(520, 0.04); }
        if (painted.size === COLS * ROWS) {
            over = true; score += 400; message = `Full screen painted! Final score ${score}.`;
        }
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Complete' : `${painted.size}/${COLS * ROWS} tiles`; },
        get over() { return over; },
        get message() { return message; },
        move(dc, dr, playBeep) { stepPlayer(dc, dr, playBeep); },
        key(k, playBeep) {
            if (k === 'ArrowLeft') stepPlayer(-1, 0, playBeep);
            if (k === 'ArrowRight') stepPlayer(1, 0, playBeep);
            if (k === 'ArrowUp') stepPlayer(0, -1, playBeep);
            if (k === 'ArrowDown') stepPlayer(0, 1, playBeep);
        },
        step(dt) {
            if (over) return;
            chaser.t += dt;
            if (chaser.t >= (mode === 'b' ? 0.55 : 0.85)) {
                chaser.t = 0;
                if (chaser.c !== px) chaser.c += Math.sign(px - chaser.c);
                else if (chaser.r !== py) chaser.r += Math.sign(py - chaser.r);
                if (chaser.c === px && chaser.r === py) { over = true; message = `Tagged! Painted ${painted.size}/${COLS * ROWS} tiles.`; }
            }
        },
        draw() {
            if (!pen) return;
            // Classic Amstrad CPC Mode-1 crisp 4-colour grid (GT65 green phosphor palette!)
            pen.fillStyle = '#04140a'; pen.fillRect(0, 0, W, H);
            for (let r = 0; r < ROWS; r++) {
                for (let c = 0; c < COLS; c++) {
                    const isOn = painted.has(`${c},${r}`);
                    pen.fillStyle = isOn ? '#16a34a' : '#0b2917';
                    pen.fillRect(c * CW + 2, r * CH + 2, CW - 4, CH - 4);
                }
            }
            pen.fillStyle = '#f43f5e'; pen.fillRect(chaser.c * CW + 9, chaser.r * CH + 9, 22, 22);
            pen.fillStyle = '#fef08a'; pen.fillRect(px * CW + 10, py * CH + 10, 20, 20);
        },
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = W; canvas.height = H;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                const tc = Math.floor(((e.clientX - box.left) / box.width) * COLS);
                const tr = Math.floor(((e.clientY - box.top) / box.height) * ROWS);
                if (Math.abs(tc - px) >= Math.abs(tr - py)) stepPlayer(Math.sign(tc - px), 0, playBeep);
                else stepPlayer(0, Math.sign(tr - py), playBeep);
            });
            host.appendChild(canvas); this.draw();
        },
    };
}

export const GAME = {
    id: 'chalk-trail',
    system: 'amstrad',
    name: 'Chalk Trail',
    tagline: 'Amstrad CPC 464 style: paint every Mode-1 green phosphor grid cell while evading chasers.',
    games: { a: 'Relaxed Pace', b: 'Fast Chaser' },
    how: [
        'Use arrow keys (or tap adjacent cells) to guide the yellow marker across all 40 tiles.',
        'Every tile visited flips bright green phosphor for +50 points; finish all 40 for +400 bonus!',
        'Original open-source game crafted for the 1984 Amstrad CPC 464 museum exhibit.',
    ],
    controls: 'Arrow keys or tap tiles on the CRT. V cycles 3D hardware camera; R resets.',
    about: '100% original open-source tribute to 1984 Amstrad CPC 464 crisp Mode-1 grid games.',
    create: createChalkTrail,
};
