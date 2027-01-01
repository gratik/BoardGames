// Crate Lift (Amstrad CPC 464, 1984 style) — 100% original green-phosphor push-box Sokoban (B-571).
export function createCrateLift({ mode = 'a' } = {}) {
    const COLS = 7, ROWS = 5, CW = 42, CH = 36, ox = 13, oy = 10;
    let px = 1, py = 2, moves = 0, score = 0, over = false;
    let crates = mode === 'b' ? [{ c: 2, r: 2 }, { c: 3, r: 1 }] : [{ c: 2, r: 2 }, { c: 3, r: 3 }];
    const goals = mode === 'b' ? [{ c: 5, r: 2 }, { c: 5, r: 1 }] : [{ c: 5, r: 2 }, { c: 5, r: 3 }];
    let canvas = null, pen = null;
    let message = 'Push both yellow crates onto the bright green phosphor floor goals!';

    function draw() {
        if (!pen) return;
        pen.fillStyle = '#04140a'; pen.fillRect(0, 0, 320, 200);
        for (let r = 0; r < ROWS; r++) {
            for (let c = 0; c < COLS; c++) {
                const wall = r === 0 || r === ROWS - 1 || c === 0 || c === COLS - 1;
                pen.fillStyle = wall ? '#14532d' : '#082414';
                pen.fillRect(ox + c * CW + 1, oy + r * CH + 1, CW - 2, CH - 2);
            }
        }
        for (const g of goals) {
            pen.strokeStyle = '#4ade80'; pen.lineWidth = 2;
            pen.strokeRect(ox + g.c * CW + 8, oy + g.r * CH + 6, CW - 16, CH - 12);
        }
        for (const cr of crates) {
            pen.fillStyle = '#facc15';
            pen.fillRect(ox + cr.c * CW + 7, oy + cr.r * CH + 5, CW - 14, CH - 10);
        }
        pen.fillStyle = '#f8fafc';
        pen.beginPath(); pen.arc(ox + px * CW + CW / 2, oy + py * CH + CH / 2, 10, 0, Math.PI * 2); pen.fill();
    }

    function move(dc, dr, playBeep) {
        if (over) return false;
        const nc = px + dc, nr = py + dr;
        if (nc <= 0 || nc >= COLS - 1 || nr <= 0 || nr >= ROWS - 1) return false;
        const crate = crates.find((x) => x.c === nc && x.r === nr);
        if (crate) {
            const bc = nc + dc, br = nr + dr;
            if (bc <= 0 || bc >= COLS - 1 || br <= 0 || br >= ROWS - 1) return false;
            if (crates.some((x) => x.c === bc && x.r === br)) return false;
            crate.c = bc; crate.r = br;
            playBeep?.(420, 0.05);
        }
        px = nc; py = nr; moves++;
        const done = goals.every((g) => crates.some((cr) => cr.c === g.c && cr.r === g.r));
        if (done) {
            over = true;
            score = Math.max(100, 450 - moves * 10);
            message = `Warehouse cleared in ${moves} steps! Score ${score}.`;
        }
        draw();
        return true;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Cleared' : `Moves ${moves}`; },
        get over() { return over; },
        get message() { return message; },
        move,
        key(k, playBeep) {
            if (k === 'ArrowLeft') move(-1, 0, playBeep);
            if (k === 'ArrowRight') move(1, 0, playBeep);
            if (k === 'ArrowUp') move(0, -1, playBeep);
            if (k === 'ArrowDown') move(0, 1, playBeep);
        },
        draw,
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = 320; canvas.height = 200;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                const tc = Math.floor((((e.clientX - box.left) / box.width) * 320 - ox) / CW);
                const tr = Math.floor((((e.clientY - box.top) / box.height) * 200 - oy) / CH);
                if (Math.abs(tc - px) >= Math.abs(tr - py)) move(Math.sign(tc - px), 0, playBeep);
                else move(0, Math.sign(tr - py), playBeep);
            });
            host.appendChild(canvas); draw();
        },
    };
}

export const GAME = {
    id: 'crate-lift',
    system: 'amstrad',
    name: 'Crate Lift',
    tagline: 'Amstrad CPC 464 style: slide yellow warehouse crates onto GT65 green phosphor goal pads.',
    games: { a: 'Twin Lanes', b: 'Upper Dock' },
    how: [
        'Use arrow keys (or tap adjacent tiles) to walk and push crates forward.',
        'You can only push one crate at a time — never pull!',
        'Original open-source game crafted for the 1984 Amstrad CPC 464 exhibit.',
    ],
    controls: 'Arrow keys or tap adjacent cells inside the green CRT.',
    about: '100% original open-source tribute to 1984 Amstrad CPC warehouse push-box puzzles.',
    create: createCrateLift,
};
