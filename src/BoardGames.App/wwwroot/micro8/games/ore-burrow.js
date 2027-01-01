// Ore Burrow (Atari 800XL, 1983 style) — 100% original boulder-dodging dirt digger (B-557).
export function createOreBurrow({ mode = 'a' } = {}) {
    const COLS = 10, ROWS = 6, CW = 32, CH = 32;
    const W = COLS * CW, H = ROWS * CH;
    let px = 1, py = 1, score = 0, over = false;
    let grid = Array.from({ length: ROWS }, (_, r) => Array.from({ length: COLS }, (_, c) => {
        if (r === 1 && c === 1) return 0; // empty
        if ((r + c) % 4 === 0) return 2; // gem
        return 1; // soil
    }));
    let rock = { c: 5, r: 0, t: 0 };
    let canvas = null, pen = null;
    let message = 'Tunnel through warm amber soil and scoop every sparkling cyan gem!';

    function stepPlayer(dc, dr, playBeep) {
        if (over) return;
        const nc = Math.max(0, Math.min(COLS - 1, px + dc));
        const nr = Math.max(0, Math.min(ROWS - 1, py + dr));
        px = nc; py = nr;
        if (grid[py][px] === 2) { score += 120; playBeep?.(720, 0.06, 'triangle'); message = `Gem recovered! Score ${score}.`; }
        else if (grid[py][px] === 1) { score += 15; playBeep?.(260, 0.03); }
        grid[py][px] = 0;
        const left = grid.flat().filter((x) => x === 2).length;
        if (left === 0) { over = true; score += 300; message = `Shaft cleared! Final score ${score}.`; }
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Ore'; },
        get roundLabel() { return over ? 'Cleared' : `Gems ${grid.flat().filter((x) => x === 2).length}`; },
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
            rock.t += dt;
            if (rock.t >= (mode === 'b' ? 0.55 : 0.85)) {
                rock.t = 0;
                if (rock.r + 1 < ROWS && grid[rock.r + 1][rock.c] === 0) rock.r++;
                else if (rock.r + 1 < ROWS && rock.c !== px) { rock.c = (rock.c + 1) % COLS; rock.r = 0; }
                if (rock.c === px && rock.r === py) { over = true; message = `Boulder tumbled! Final score ${score}.`; }
            }
        },
        draw() {
            if (!pen) return;
            pen.fillStyle = '#120b05'; pen.fillRect(0, 0, W, H);
            for (let r = 0; r < ROWS; r++) {
                for (let c = 0; c < COLS; c++) {
                    const v = grid[r][c];
                    if (v === 1) { pen.fillStyle = '#92400e'; pen.fillRect(c * CW + 1, r * CH + 1, CW - 2, CH - 2); }
                    else if (v === 2) {
                        pen.fillStyle = '#92400e'; pen.fillRect(c * CW + 1, r * CH + 1, CW - 2, CH - 2);
                        pen.fillStyle = '#38bdf8'; pen.beginPath(); pen.arc(c * CW + 16, r * CH + 16, 7, 0, Math.PI * 2); pen.fill();
                    }
                }
            }
            pen.fillStyle = '#d6d3d1'; pen.beginPath(); pen.arc(rock.c * CW + 16, rock.r * CH + 16, 12, 0, Math.PI * 2); pen.fill();
            pen.fillStyle = '#facc15'; pen.fillRect(px * CW + 7, py * CH + 7, 18, 18);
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
    id: 'ore-burrow',
    system: 'atari800xl',
    name: 'Ore Burrow',
    tagline: 'Atari 800XL style: dig amber soil tunnels and harvest gems beneath tumbling boulders.',
    games: { a: 'Calm Shaft', b: 'Heavy Rock' },
    how: [
        'Use arrow keys (or tap adjacent cells) to tunnel through warm brown earth.',
        'Collect every glowing cyan gem while dodging falling stone boulders.',
        'Original open-source game crafted for the 1983 Atari 800XL museum exhibit.',
    ],
    controls: 'Arrow keys or tap adjacent tiles on the CRT. V cycles 3D hardware camera; R resets.',
    about: '100% original open-source tribute to 1983 Atari 8-bit colourful grid diggers.',
    create: createOreBurrow,
};
