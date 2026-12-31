// Pipe Circuit (#173): Rotate copper/phosphor pipe tiles until every node lights up!
// Generates guaranteed-solvable spanning-tree circuits centered on the power core.
const DIRS = [
    [0, -1, 1, 4], // N (bit 1, opposite S bit 4)
    [1,  0, 2, 8], // E (bit 2, opposite W bit 8)
    [0,  1, 4, 1], // S (bit 4, opposite N bit 1)
    [-1, 0, 8, 2], // W (bit 8, opposite E bit 2)
];

function rotMask(mask, steps) {
    let m = mask;
    for (let i = 0; i < ((steps % 4) + 4) % 4; i++) {
        m = ((m << 1) & 15) | ((m >> 3) & 1);
    }
    return m;
}

function generateCircuit(n, rng) {
    const masks = Array.from({ length: n }, () => Array(n).fill(0));
    const seen = Array.from({ length: n }, () => Array(n).fill(false));
    const cx = Math.floor(n / 2);
    const cy = Math.floor(n / 2);
    const stack = [[cx, cy]];
    seen[cy][cx] = true;
    while (stack.length) {
        const [x, y] = stack[stack.length - 1];
        const choices = [];
        for (const [dx, dy, bit, opp] of DIRS) {
            const nx = x + dx, ny = y + dy;
            if (nx >= 0 && nx < n && ny >= 0 && ny < n && !seen[ny][nx]) choices.push([nx, ny, bit, opp]);
        }
        if (!choices.length) { stack.pop(); continue; }
        const [nx, ny, bit, opp] = choices[Math.floor(rng() * choices.length)];
        masks[y][x] |= bit;
        masks[ny][nx] |= opp;
        seen[ny][nx] = true;
        stack.push([nx, ny]);
    }
    // Scramble rotations (ensure at least several tiles start rotated)
    const rots = masks.map((row) => row.map(() => Math.floor(rng() * 4)));
    rots[cy][cx] = 0;
    return { sol: masks, rots, cx, cy };
}

function litSet(n, sol, rots, cx, cy) {
    const lit = Array.from({ length: n }, () => Array(n).fill(false));
    const q = [[cx, cy]];
    lit[cy][cx] = true;
    let count = 1;
    while (q.length) {
        const [x, y] = q.shift();
        const cur = rotMask(sol[y][x], rots[y][x]);
        for (const [dx, dy, bit, opp] of DIRS) {
            if (!(cur & bit)) continue;
            const nx = x + dx, ny = y + dy;
            if (nx < 0 || nx >= n || ny < 0 || ny >= n || lit[ny][nx]) continue;
            const other = rotMask(sol[ny][nx], rots[ny][nx]);
            if (other & opp) {
                lit[ny][nx] = true;
                count++;
                q.push([nx, ny]);
            }
        }
    }
    return { lit, count };
}

export const GAME = {
    id: 'pipe-circuit',
    name: 'Pipe Circuit',
    like: { name: 'Netwalk / Pipe Logic', year: 1996 },
    tagline: 'Rotate phosphor copper segments until every terminal lights up from the central power core.',
    games: { a: '5×5 Grid', b: '7×7 Grid' },
    how: [
        'Click or tap any pipe tile to rotate it 90° clockwise.',
        'Segments connected back to the amber center core glow bright cyan-emerald.',
        'Light every single square on the grid to finish the circuit!',
    ],
    controls: 'Click/tap tiles to rotate · Hint snaps one misaligned tile.',
    about: 'An original Retro Tech OS rotating-circuit logic puzzle.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const n = mode === 'b' ? 7 : 5;
        const { sol, rots, cx, cy } = generateCircuit(n, rng);
        return {
            n, sol, rots, cx, cy,
            moves: 0,
            score: 0,
            won: false,
            get over() { return this.won; },
            rotate(x, y) {
                if (this.over) return false;
                rots[y][x] = (rots[y][x] + 1) % 4;
                this.moves++;
                const { count } = litSet(n, sol, rots, cx, cy);
                if (count === n * n) {
                    this.won = true;
                    this.score = Math.max(50, n * n * 20 - this.moves * 2);
                }
                return true;
            },
            hint() {
                if (this.over) return null;
                for (let y = 0; y < n; y++) {
                    for (let x = 0; x < n; x++) {
                        if (rotMask(sol[y][x], rots[y][x]) !== sol[y][x]) {
                            rots[y][x] = 0;
                            const { count } = litSet(n, sol, rots, cx, cy);
                            if (count === n * n) { this.won = true; this.score = Math.max(50, n * n * 20 - this.moves * 2); }
                            return [x, y];
                        }
                    }
                }
                return null;
            },
            render(stage, { onChange, say }) {
                stage.innerHTML = '';
                const { lit, count } = litSet(n, sol, rots, cx, cy);
                const info = document.createElement('div');
                info.className = 'lg-pill';
                info.textContent = `Lit: ${count}/${n * n} · Turns: ${this.moves}`;
                stage.appendChild(info);

                const board = document.createElement('div');
                board.className = 'lg-pipes';
                board.style.gridTemplateColumns = `repeat(${n}, auto)`;
                for (let y = 0; y < n; y++) {
                    for (let x = 0; x < n; x++) {
                        const btn = document.createElement('button');
                        btn.type = 'button';
                        btn.className = 'lg-pipe-btn';
                        const m = rotMask(sol[y][x], rots[y][x]);
                        const col = x === cx && y === cy ? '#fbbf24' : lit[y][x] ? '#5ff5e4' : '#64748b';
                        const segs = [
                            m & 1 ? `<line x1="25" y1="25" x2="25" y2="0" stroke="${col}" stroke-width="8"/>` : '',
                            m & 2 ? `<line x1="25" y1="25" x2="50" y2="25" stroke="${col}" stroke-width="8"/>` : '',
                            m & 4 ? `<line x1="25" y1="25" x2="25" y2="50" stroke="${col}" stroke-width="8"/>` : '',
                            m & 8 ? `<line x1="25" y1="25" x2="0" y2="25" stroke="${col}" stroke-width="8"/>` : '',
                        ].join('');
                        const hub = `<circle cx="25" cy="25" r="${x === cx && y === cy ? 11 : 7}" fill="${col}"/>`;
                        btn.innerHTML = `<svg viewBox="0 0 50 50">${segs}${hub}</svg>`;
                        btn.addEventListener('click', () => {
                            this.rotate(x, y);
                            if (this.won) say(`Circuit complete in ${this.moves} turns! +${this.score} pts.`);
                            onChange();
                        });
                        board.appendChild(btn);
                    }
                }
                stage.appendChild(board);
            },
        };
    },
};
