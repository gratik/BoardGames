// Nonogram / Picross (#219): Reveal hidden retro pixel icons from row/col run clues.
const PUZZLES = {
    a: {
        name: 'Heart',
        sol: [
            [0, 1, 0, 1, 0],
            [1, 1, 1, 1, 1],
            [1, 1, 1, 1, 1],
            [0, 1, 1, 1, 0],
            [0, 0, 1, 0, 0],
        ],
    },
    b: {
        name: 'Crown',
        sol: [
            [1, 0, 1, 0, 1],
            [1, 1, 1, 1, 1],
            [1, 1, 1, 1, 1],
            [1, 0, 0, 0, 1],
            [1, 1, 1, 1, 1],
        ],
    },
};

function runs(arr) {
    const out = [];
    let c = 0;
    for (const v of arr) {
        if (v) c++;
        else if (c) { out.push(c); c = 0; }
    }
    if (c) out.push(c);
    return out.length ? out.join(' ') : '0';
}

export const GAME = {
    id: 'nonogram',
    name: 'Picross (Nonogram)',
    like: { name: 'Nonogram / Picross', year: 1987 },
    tagline: 'Fill grid squares from numeric row and column clues to reveal hidden retro pixel icons.',
    games: { a: 'Heart (5×5)', b: 'Crown (5×5)' },
    how: [
        'Each clue shows the lengths of consecutive filled cyan runs in that row or column.',
        'Click squares to fill or clear them until every single clue matches!',
        'Use Hint anytime to fill one correct missing pixel.',
    ],
    controls: 'Click squares to toggle cyan pixel ink.',
    about: 'A crisp phosphor homage to 1987 Japanese picture-logic grids.',
    create({ mode = 'a' } = {}) {
        const p = PUZZLES[mode === 'b' ? 'b' : 'a'];
        const n = 5;
        const grid = Array.from({ length: n }, () => Array(n).fill(0));
        const rowClues = p.sol.map(runs);
        const colClues = Array.from({ length: n }, (_, c) => runs(p.sol.map((r) => r[c])));

        return {
            n, grid, rowClues, colClues, score: 0, over: false,
            message: 'Fill squares matching every row & column run clue!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return this.over ? p.name : '5×5'; },
            check() {
                const ok = p.sol.every((row, r) => row.every((v, c) => v === this.grid[r][c]));
                if (ok) {
                    this.over = true;
                    this.score = 250;
                    this.message = `Revealed: ${p.name}! +250`;
                }
            },
            toggle(r, c) {
                if (this.over) return false;
                this.grid[r][c] ^= 1;
                this.check();
                return true;
            },
            hint() {
                if (this.over) return false;
                for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
                    if (this.grid[r][c] !== p.sol[r][c]) {
                        this.grid[r][c] = p.sol[r][c];
                        this.message = `Hint updated (${r + 1}, ${c + 1})!`;
                        this.check();
                        return true;
                    }
                }
                return false;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const g = document.createElement('div');
                g.className = 'ng-grid';
                g.style.gridTemplateColumns = `48px repeat(${n}, 42px)`;
                g.appendChild(document.createElement('div'));
                this.colClues.forEach((cl) => {
                    const d = document.createElement('div');
                    d.className = 'ng-clue'; d.textContent = cl; g.appendChild(d);
                });
                for (let r = 0; r < n; r++) {
                    const rc = document.createElement('div');
                    rc.className = 'ng-clue'; rc.textContent = this.rowClues[r]; g.appendChild(rc);
                    for (let c = 0; c < n; c++) {
                        const b = document.createElement('button');
                        b.type = 'button';
                        b.className = `ng-cell${this.grid[r][c] ? ' is-fill' : ''}`;
                        b.addEventListener('click', () => { if (this.toggle(r, c)) { beep(this.over ? 880 : 540, 0.04); onChange(); } });
                        g.appendChild(b);
                    }
                }
                el.appendChild(g);
            },
        };
    },
};
