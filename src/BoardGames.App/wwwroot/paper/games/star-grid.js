// Star Grid (#167): Place 1 star per row, column, and colored region with no touching!
const REGION_COLORS = ['#fef3c7', '#dbeafe', '#dcfce7', '#fce7f3', '#ede9fe', '#ffedd5'];

const PUZZLES = {
    a: {
        n: 5,
        regions: [
            [0, 0, 1, 1, 1],
            [0, 0, 2, 1, 1],
            [2, 2, 2, 4, 4],
            [3, 3, 3, 4, 4],
            [3, 3, 3, 4, 4],
        ],
        // Valid 5x5 star placement (1 per row/col/region, non-adjacent even diagonally!)
        sol: [[0, 0], [1, 3], [2, 1], [3, 4], [4, 2]],
    },
    b: {
        n: 6,
        regions: [
            [0, 0, 0, 1, 1, 2],
            [0, 3, 1, 1, 2, 2],
            [3, 3, 3, 1, 4, 2],
            [3, 5, 4, 4, 4, 4],
            [5, 5, 5, 4, 4, 4],
            [5, 5, 5, 5, 4, 4],
        ],
        sol: [[0, 1], [1, 3], [2, 5], [3, 0], [4, 2], [5, 4]],
    },
};

export const GAME = {
    id: 'star-grid',
    name: 'Star Grid',
    like: { name: 'Star Battle', year: 2003 },
    tagline: 'Place one star in every row, column, and shaded region — no two stars may touch.',
    games: { a: '5×5 Sheet', b: '6×6 Sheet' },
    how: [
        'Click any square to place or remove a gold star.',
        'Every row, column, and tinted region needs exactly 1 star.',
        'Stars cannot touch orthogonally or diagonally (red glow flags conflicts).',
    ],
    controls: 'Click squares to toggle ★ stars · Hint reveals one correct star.',
    about: 'An original graph-paper logic puzzle in the spirit of modern Star Battle sheets.',
    create({ mode = 'a' } = {}) {
        const p = PUZZLES[mode === 'b' ? 'b' : 'a'];
        const grid = Array.from({ length: p.n }, () => Array(p.n).fill(false));

        const state = {
            n: p.n,
            regions: p.regions,
            grid,
            score: 0,
            over: false,
            message: 'Place 1 star per row, column, and tinted region!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() {
                let s = 0;
                for (const row of this.grid) for (const x of row) if (x) s++;
                return `${s}/${this.n} ★`;
            },
            hasConflict(r, c) {
                if (!this.grid[r][c]) return false;
                for (let i = 0; i < this.n; i++) {
                    if (i !== c && this.grid[r][i]) return true;
                    if (i !== r && this.grid[i][c]) return true;
                }
                const reg = this.regions[r][c];
                for (let rr = 0; rr < this.n; rr++) for (let cc = 0; cc < this.n; cc++) {
                    if (rr === r && cc === c) continue;
                    if (this.grid[rr][cc] && (this.regions[rr][cc] === reg || (Math.abs(rr - r) <= 1 && Math.abs(cc - c) <= 1))) return true;
                }
                return false;
            },
            check() {
                let stars = 0;
                for (let r = 0; r < this.n; r++) for (let c = 0; c < this.n; c++) {
                    if (this.grid[r][c]) {
                        stars++;
                        if (this.hasConflict(r, c)) return;
                    }
                }
                if (stars === this.n) {
                    this.over = true;
                    this.score = this.n === 6 ? 320 : 240;
                    this.message = `All ${this.n} stars placed cleanly! +${this.score}`;
                }
            },
            toggle(r, c) {
                if (this.over) return false;
                this.grid[r][c] = !this.grid[r][c];
                this.check();
                return true;
            },
            hint() {
                if (this.over) return false;
                for (const [r, c] of p.sol) {
                    if (!this.grid[r][c]) {
                        this.grid[r][c] = true;
                        this.message = `Hint placed a star at row ${r + 1}, col ${c + 1}.`;
                        this.check();
                        return true;
                    }
                }
                return false;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.style.cssText = `display:grid;grid-template-columns:repeat(${this.n}, 54px);gap:4px;`;
                for (let r = 0; r < this.n; r++) for (let c = 0; c < this.n; c++) {
                    const btn = document.createElement('button');
                    btn.type = 'button';
                    const on = this.grid[r][c];
                    const bad = this.hasConflict(r, c);
                    const bg = bad ? '#fee2e2' : REGION_COLORS[this.regions[r][c] % REGION_COLORS.length];
                    btn.style.cssText = `width:54px;height:54px;border-radius:6px;border:2px solid ${bad ? '#b42318' : '#1e3252'};background:${bg};font:800 1.45rem Georgia,serif;color:${bad ? '#b42318' : '#b45309'};cursor:pointer;`;
                    btn.textContent = on ? '★' : '';
                    btn.addEventListener('click', () => {
                        if (this.toggle(r, c)) {
                            beep(this.over ? 880 : bad ? 220 : 620, 0.05);
                            onChange();
                        }
                    });
                    wrap.appendChild(btn);
                }
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
