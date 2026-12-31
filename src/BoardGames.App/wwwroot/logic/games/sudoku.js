// Sudoku (#171): Authentic 6x6 Quick & 9x9 Classic with live conflict highlights & hints.
const BASE_6 = [
    [1,2,3,4,5,6], [4,5,6,1,2,3], [2,3,1,5,6,4],
    [5,6,4,2,3,1], [3,1,2,6,4,5], [6,4,5,3,1,2],
];
const MASK_6 = [
    [1,0,1,0,1,0], [0,1,0,1,0,1], [1,1,0,0,1,0],
    [0,1,0,0,1,1], [1,0,1,0,1,0], [0,1,0,1,0,1],
];

const BASE_9 = [
    [5,3,4,6,7,8,9,1,2], [6,7,2,1,9,5,3,4,8], [1,9,8,3,4,2,5,6,7],
    [8,5,9,7,6,1,4,2,3], [4,2,6,8,5,3,7,9,1], [7,1,3,9,2,4,8,5,6],
    [9,6,1,5,3,7,2,8,4], [2,8,7,4,1,9,6,3,5], [3,4,5,2,8,6,1,7,9],
];
const MASK_9 = [
    [1,1,0,0,1,0,0,0,0], [1,0,0,1,1,1,0,0,0], [0,1,1,0,0,0,0,1,0],
    [1,0,0,0,1,0,0,0,1], [1,0,0,1,0,1,0,0,1], [1,0,0,0,1,0,0,0,1],
    [0,1,0,0,0,0,1,1,0], [0,0,0,1,1,1,0,0,1], [0,0,0,0,1,0,0,1,1],
];

function permuteBoard(base, mask, n, rng) {
    // Shuffle digits 1..n deterministically for endless fresh puzzles preserving validity
    const map = Array.from({ length: n }, (_, i) => i + 1);
    for (let i = n - 1; i > 0; i--) {
        const j = Math.floor(rng() * (i + 1));
        [map[i], map[j]] = [map[j], map[i]];
    }
    const sol = base.map((r) => r.map((v) => map[v - 1]));
    const given = mask.map((r) => r.slice());
    const grid = sol.map((r, y) => r.map((v, x) => (given[y][x] ? v : 0)));
    return { sol, given, grid };
}

export const GAME = {
    id: 'sudoku',
    name: 'Sudoku',
    like: { name: 'Number Place / Sudoku', year: 1979 },
    tagline: 'Fill every row, column, and sub-box with unique digits — choose 6×6 Quick or 9×9 Classic.',
    games: { a: '6×6 Quick', b: '9×9 Classic' },
    how: [
        'Tap any empty cell (or click to select it), then press 1–9 on screen or your keyboard.',
        'Conflicting duplicates light up red immediately.',
        'Use Hint to fill one random blank cell cleanly.',
    ],
    controls: 'Click cell · Press 1–9 (Backspace clears) · Hint reveals one cell.',
    about: 'A clean Retro Tech OS desk edition of the classic 1979 number-placement puzzle.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const n = mode === 'b' ? 9 : 6;
        const boxR = n === 9 ? 3 : 2;
        const boxC = 3;
        const { sol, given, grid } = permuteBoard(n === 9 ? BASE_9 : BASE_6, n === 9 ? MASK_9 : MASK_6, n, rng);
        return {
            n,
            sol,
            given,
            grid,
            sel: null,
            score: 0,
            won: false,
            get over() { return this.won; },
            hasConflict(r, c) {
                const v = this.grid[r][c];
                if (!v) return false;
                for (let i = 0; i < n; i++) {
                    if (i !== c && this.grid[r][i] === v) return true;
                    if (i !== r && this.grid[i][c] === v) return true;
                }
                const br = Math.floor(r / boxR) * boxR;
                const bc = Math.floor(c / boxC) * boxC;
                for (let dr = 0; dr < boxR; dr++) {
                    for (let dc = 0; dc < boxC; dc++) {
                        if ((br + dr !== r || bc + dc !== c) && this.grid[br + dr][bc + dc] === v) return true;
                    }
                }
                return false;
            },
            set(r, c, v) {
                if (this.over || this.given[r][c]) return false;
                this.grid[r][c] = v;
                let filled = true;
                let ok = true;
                for (let y = 0; y < n; y++) {
                    for (let x = 0; x < n; x++) {
                        if (!this.grid[y][x]) filled = false;
                        else if (this.hasConflict(y, x)) ok = false;
                    }
                }
                if (filled && ok) {
                    this.won = true;
                    this.score = n === 9 ? 500 : 250;
                }
                return true;
            },
            hint() {
                if (this.over) return null;
                const blanks = [];
                for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) if (this.grid[y][x] !== this.sol[y][x]) blanks.push([y, x]);
                if (!blanks.length) return null;
                const [r, c] = blanks[Math.floor(rng() * blanks.length)];
                this.set(r, c, this.sol[r][c]);
                return [r, c];
            },
            render(stage, { onChange, say }) {
                stage.innerHTML = '';
                const gEl = document.createElement('div');
                gEl.className = 'lg-grid';
                gEl.style.gridTemplateColumns = `repeat(${n}, auto)`;
                for (let r = 0; r < n; r++) {
                    for (let c = 0; c < n; c++) {
                        const cell = document.createElement('button');
                        cell.type = 'button';
                        cell.className = 'lg-cell';
                        if (this.given[r][c]) cell.classList.add('given');
                        if (this.sel && this.sel[0] === r && this.sel[1] === c) cell.classList.add('selected');
                        if (this.hasConflict(r, c)) cell.classList.add('bad');
                        if ((c + 1) % boxC === 0 && c + 1 < n) cell.classList.add('box-r');
                        if ((r + 1) % boxR === 0 && r + 1 < n) cell.classList.add('box-b');
                        cell.textContent = this.grid[r][c] ? String(this.grid[r][c]) : '';
                        cell.addEventListener('click', () => {
                            if (this.given[r][c]) return;
                            this.sel = [r, c];
                            onChange();
                        });
                        gEl.appendChild(cell);
                    }
                }
                stage.appendChild(gEl);

                const pad = document.createElement('div');
                pad.className = 'lg-numpad';
                for (let v = 1; v <= n; v++) {
                    const b = document.createElement('button');
                    b.textContent = String(v);
                    b.addEventListener('click', () => {
                        if (!this.sel) return;
                        this.set(this.sel[0], this.sel[1], v);
                        if (this.won) say(`Sudoku solved! +${this.score} pts.`);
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
                if (k === 'Backspace' || k === 'Delete' || k === '0') {
                    this.set(this.sel[0], this.sel[1], 0);
                    onChange();
                } else if (/^[1-9]$/.test(k) && Number(k) <= n) {
                    this.set(this.sel[0], this.sel[1], Number(k));
                    if (this.won) say(`Sudoku solved! +${this.score} pts.`);
                    onChange();
                }
            },
        };
    },
};
