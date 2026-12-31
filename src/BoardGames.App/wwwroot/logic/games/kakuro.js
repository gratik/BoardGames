// Kakuro (#172): Cross-sum logic grids with unique digits per run.
// Clean exact verified puzzles (row/col clues auto-computed from solution!)
const VERIFIED = [
    {
        mode: 'a',
        grid: [
            [4, 2, 1],
            [3, 1, 5],
            [2, 4, 3],
        ],
    },
    {
        mode: 'a',
        grid: [
            [1, 3, 2],
            [4, 2, 6],
            [2, 5, 1],
        ],
    },
    {
        mode: 'b',
        grid: [
            [2, 5, 1, 4],
            [6, 1, 4, 2],
            [3, 2, 6, 1],
            [1, 4, 3, 5],
        ],
    },
    {
        mode: 'b',
        grid: [
            [3, 1, 5, 2],
            [2, 4, 1, 6],
            [5, 2, 3, 1],
            [1, 6, 2, 4],
        ],
    },
];

function rowSum(g, r) { return g[r].reduce((a, b) => a + b, 0); }
function colSum(g, c) { return g.reduce((a, row) => a + row[c], 0); }

export const GAME = {
    id: 'kakuro',
    name: 'Kakuro',
    like: { name: 'Cross Sums / Kakuro', year: 1950 },
    tagline: 'Fill every row and column using digits 1–9 with no repeats to hit every amber sum clue.',
    games: { a: '3×3 Starter', b: '4×4 Cross-Sum' },
    how: [
        'Each amber border cell displays the exact sum required across that row or column.',
        'Every digit inside a run must be unique (no repeating digits in the same row or column).',
        'Tap a cell and press digits 1–9 (or use your keyboard).',
    ],
    controls: 'Click cell · Press 1–9 · Backspace clears · Hint fills one cell.',
    about: 'A clean retro-terminal adaptation of classic 1950s Cross-Sums puzzles.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const pool = VERIFIED.filter((p) => p.mode === mode);
        const sol = pool[Math.floor(rng() * pool.length)].grid;
        const n = sol.length;
        const rTargets = sol.map((_, r) => rowSum(sol, r));
        const cTargets = sol[0].map((_, c) => colSum(sol, c));
        const grid = Array.from({ length: n }, () => Array(n).fill(0));
        // Seed one helpful given cell at [0,0]
        const given = Array.from({ length: n }, () => Array(n).fill(false));
        given[0][0] = true;
        grid[0][0] = sol[0][0];

        return {
            n, sol, grid, given, rTargets, cTargets,
            sel: null,
            score: 0,
            won: false,
            get over() { return this.won; },
            checkWin() {
                for (let r = 0; r < n; r++) {
                    const row = grid[r];
                    if (row.includes(0) || new Set(row).size !== n || rowSum(grid, r) !== rTargets[r]) return false;
                }
                for (let c = 0; c < n; c++) {
                    const col = grid.map((row) => row[c]);
                    if (new Set(col).size !== n || colSum(grid, c) !== cTargets[c]) return false;
                }
                this.won = true;
                this.score = n * n * 35;
                return true;
            },
            set(r, c, v) {
                if (this.over || given[r][c]) return false;
                grid[r][c] = v;
                this.checkWin();
                return true;
            },
            hint() {
                if (this.over) return null;
                const blanks = [];
                for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) if (grid[r][c] !== sol[r][c]) blanks.push([r, c]);
                if (!blanks.length) return null;
                const [r, c] = blanks[Math.floor(rng() * blanks.length)];
                this.set(r, c, sol[r][c]);
                return [r, c];
            },
            render(stage, { onChange, say }) {
                stage.innerHTML = '';
                const gEl = document.createElement('div');
                gEl.className = 'lg-grid';
                gEl.style.gridTemplateColumns = `repeat(${n + 1}, auto)`;
                // Top clue row
                const corner = document.createElement('div');
                corner.className = 'lg-cell clue';
                corner.textContent = '╲';
                gEl.appendChild(corner);
                for (let c = 0; c < n; c++) {
                    const cl = document.createElement('div');
                    cl.className = 'lg-cell clue';
                    cl.textContent = `↓${cTargets[c]}`;
                    gEl.appendChild(cl);
                }
                for (let r = 0; r < n; r++) {
                    const rl = document.createElement('div');
                    rl.className = 'lg-cell clue';
                    rl.textContent = `${rTargets[r]}→`;
                    gEl.appendChild(rl);
                    for (let c = 0; c < n; c++) {
                        const cell = document.createElement('button');
                        cell.type = 'button';
                        cell.className = 'lg-cell';
                        if (given[r][c]) cell.classList.add('given');
                        if (this.sel && this.sel[0] === r && this.sel[1] === c) cell.classList.add('selected');
                        const v = grid[r][c];
                        if (v && (grid[r].filter((x) => x === v).length > 1 || grid.map((rw) => rw[c]).filter((x) => x === v).length > 1)) {
                            cell.classList.add('bad');
                        }
                        cell.textContent = v ? String(v) : '';
                        cell.addEventListener('click', () => {
                            if (given[r][c]) return;
                            this.sel = [r, c];
                            onChange();
                        });
                        gEl.appendChild(cell);
                    }
                }
                stage.appendChild(gEl);

                const pad = document.createElement('div');
                pad.className = 'lg-numpad';
                for (let v = 1; v <= 9; v++) {
                    const b = document.createElement('button');
                    b.textContent = String(v);
                    b.addEventListener('click', () => {
                        if (!this.sel) return;
                        this.set(this.sel[0], this.sel[1], v);
                        if (this.won) say(`Cross-sums solved! +${this.score} pts.`);
                        onChange();
                    });
                    pad.appendChild(b);
                }
                const clr = document.createElement('button');
                clr.textContent = '⌫';
                clr.addEventListener('click', () => {
                    if (!this.sel) return;
                    this.set(this.sel[0], this.sel[1], 0);
                    onChange();
                });
                pad.appendChild(clr);
                stage.appendChild(pad);
            },
            onKey(k, { onChange, say }) {
                if (!this.sel || this.over) return;
                if (k === 'Backspace' || k === '0') { this.set(this.sel[0], this.sel[1], 0); onChange(); }
                else if (/^[1-9]$/.test(k)) {
                    this.set(this.sel[0], this.sel[1], Number(k));
                    if (this.won) say(`Cross-sums solved! +${this.score} pts.`);
                    onChange();
                }
            },
        };
    },
};
