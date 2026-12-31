// Whitewash Towers (#179): Cliffside 5x5 abstract builder inspired by Santorini.
const N = 5;

export const GAME = {
    id: 'whitewash-towers',
    name: 'Whitewash Towers',
    like: { name: 'Santorini', year: 2016 },
    tagline: 'Move your cliffside builders, stack whitewashed stories, and climb onto level 3 before your rival.',
    games: { a: 'vs AI', b: '2P Local' },
    how: [
        'Each turn has 2 steps: Move one of your builders (up at most 1 story), then Build on an adjacent square.',
        'Levels 1–3 add whitewashed walls; building on level 3 caps it with a blue dome!',
        'Climb onto a level-3 tower to win immediately.',
    ],
    controls: 'Click a builder (● / ▲), click a dashed square to move, then click to build.',
    about: 'An original sunlit Aegean cliffside builder abstract.',
    create({ mode = 'a' } = {}) {
        const vsAi = mode === 'a';
        const heights = Array.from({ length: N }, () => Array(N).fill(0));
        const domes = Array.from({ length: N }, () => Array(N).fill(false));
        const workers = [
            { p: 1, r: 1, c: 1 }, { p: 1, r: 3, c: 3 },
            { p: 2, r: 1, c: 3 }, { p: 2, r: 3, c: 1 },
        ];
        const occ = (r, c) => workers.find((w) => w.r === r && w.c === c);
        const adj = (r1, c1, r2, c2) => Math.abs(r1 - r2) <= 1 && Math.abs(c1 - c2) <= 1 && !(r1 === r2 && c1 === c2);

        const state = {
            heights, domes, workers, vsAi,
            turn: 1, phase: 'select', sel: -1, movedIdx: -1,
            score: 0, over: false, turns: 1,
            message: 'Blue ●: pick a builder to move!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return this.turn === 1 ? 'Blue ●' : 'Coral ▲'; },
            movesFor(idx) {
                const w = this.workers[idx];
                const out = [];
                for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
                    if (!adj(w.r, w.c, r, c) || this.domes[r][c] || occ(r, c)) continue;
                    if (this.heights[r][c] <= this.heights[w.r][w.c] + 1) out.push([r, c]);
                }
                return out;
            },
            buildsFor(idx) {
                const w = this.workers[idx];
                const out = [];
                for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
                    if (!adj(w.r, w.c, r, c) || this.domes[r][c] || occ(r, c)) continue;
                    out.push([r, c]);
                }
                return out;
            },
            click(r, c) {
                if (this.over) return false;
                if (this.phase === 'select' || this.phase === 'move') {
                    const wi = this.workers.findIndex((w) => w.r === r && w.c === c && w.p === this.turn);
                    if (wi >= 0) {
                        this.sel = wi; this.phase = 'move';
                        this.message = 'Click a green dashed square to move!';
                        return true;
                    }
                    if (this.phase === 'move' && this.sel >= 0 && this.movesFor(this.sel).some(([mr, mc]) => mr === r && mc === c)) {
                        const w = this.workers[this.sel];
                        w.r = r; w.c = c;
                        if (this.heights[r][c] === 3) {
                            this.over = true;
                            this.score = this.turn === 1 ? 300 : 0;
                            this.message = `${this.turn === 1 ? 'Blue ●' : 'Coral ▲'} reached level 3 and WINS!`;
                            return true;
                        }
                        this.movedIdx = this.sel;
                        this.phase = 'build';
                        this.message = 'Now click an adjacent square to build!';
                        return true;
                    }
                } else if (this.phase === 'build') {
                    if (this.buildsFor(this.movedIdx).some(([br, bc]) => br === r && bc === c)) {
                        if (this.heights[r][c] === 3) this.domes[r][c] = true;
                        else this.heights[r][c]++;
                        this.score += this.turn === 1 ? 15 : 0;
                        this.turn = this.turn === 1 ? 2 : 1;
                        this.phase = 'select'; this.sel = -1; this.movedIdx = -1; this.turns++;
                        this.message = `${this.turn === 1 ? 'Blue ●' : 'Coral ▲'}: pick a builder!`;
                        return true;
                    }
                }
                return false;
            },
            aiTurn() {
                if (!this.vsAi || this.over || this.turn !== 2) return false;
                const indices = [2, 3].filter((i) => this.movesFor(i).length > 0);
                if (!indices.length) { this.over = true; this.score = 250; this.message = 'AI trapped — Blue WINS!'; return true; }
                // Pick highest climb move
                let best = null;
                for (const i of indices) for (const [r, c] of this.movesFor(i)) {
                    const sc = this.heights[r][c] * 10 - Math.abs(r - 2) - Math.abs(c - 2);
                    if (!best || sc > best.sc) best = { i, r, c, sc };
                }
                this.click(this.workers[best.i].r, this.workers[best.i].c);
                this.click(best.r, best.c);
                if (!this.over && this.phase === 'build') {
                    const bs = this.buildsFor(this.movedIdx);
                    if (bs.length) this.click(bs[0][0], bs[0][1]);
                }
                return true;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const grid = document.createElement('div');
                grid.className = 'wt-grid';
                const opts = this.phase === 'move' && this.sel >= 0 ? this.movesFor(this.sel)
                    : this.phase === 'build' && this.movedIdx >= 0 ? this.buildsFor(this.movedIdx) : [];

                for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
                    const b = document.createElement('button');
                    b.type = 'button';
                    const h = this.heights[r][c];
                    const d = this.domes[r][c];
                    const w = occ(r, c);
                    const isOpt = opts.some(([or, oc]) => or === r && oc === c);
                    const isSel = this.sel >= 0 && this.workers[this.sel].r === r && this.workers[this.sel].c === c;
                    b.className = `wt-cell${h ? ` h${h}` : ''}${d ? ' dome' : ''}${isSel ? ' is-sel' : ''}${isOpt ? ' is-opt' : ''}`;
                    b.textContent = d ? '∩' : w ? `${w.p === 1 ? '●' : '▲'}${h}` : h ? String(h) : '';
                    b.style.color = d ? '#fff' : w ? (w.p === 1 ? '#1d4ed8' : '#b42318') : '#1e3a8a';
                    b.addEventListener('click', () => {
                        if (this.click(r, c)) {
                            beep(this.over ? 880 : 540, 0.05);
                            onChange();
                            if (this.vsAi && !this.over && this.turn === 2) {
                                setTimeout(() => { this.aiTurn(); onChange(); }, 280);
                            }
                        }
                    });
                    grid.appendChild(b);
                }
                el.appendChild(grid);
            },
        };
        return state;
    },
};
