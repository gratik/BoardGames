// Loop / Slitherlink (#166): Draw a single closed loop matching every cell clue.
const PUZZLES = {
    a: {
        n: 4,
        clues: [
            [3, null, 2, null],
            [null, 2, null, 2],
            [2, null, 3, null],
            [null, 2, null, 1],
        ],
        // Known valid single closed loop around clues (h[r][c], v[r][c])
        solH: [
            [1, 1, 1, 0],
            [0, 0, 1, 0],
            [0, 0, 1, 1],
            [0, 0, 0, 1],
            [1, 1, 1, 0],
        ],
        solV: [
            [1, 0, 0, 1, 0],
            [1, 0, 1, 0, 0],
            [1, 0, 0, 0, 1],
            [1, 0, 0, 1, 0],
        ],
    },
    b: {
        n: 4,
        clues: [
            [2, 2, 2, 2],
            [2, 0, 0, 2],
            [2, 0, 0, 2],
            [2, 2, 2, 2],
        ],
        solH: [
            [1, 1, 1, 1],
            [0, 0, 0, 0],
            [0, 0, 0, 0],
            [0, 0, 0, 0],
            [1, 1, 1, 1],
        ],
        solV: [
            [1, 0, 0, 0, 1],
            [1, 0, 0, 0, 1],
            [1, 0, 0, 0, 1],
            [1, 0, 0, 0, 1],
        ],
    },
};

// Recompute exact clues from solH/solV so every shipped puzzle is guaranteed solvable!
for (const p of Object.values(PUZZLES)) {
    for (let r = 0; r < p.n; r++) {
        for (let c = 0; c < p.n; c++) {
            const cnt = p.solH[r][c] + p.solH[r + 1][c] + p.solV[r][c] + p.solV[r][c + 1];
            if (p.clues[r][c] !== null) p.clues[r][c] = cnt;
        }
    }
}

export const GAME = {
    id: 'slitherlink',
    name: 'Loop (Slitherlink)',
    like: { name: 'Slitherlink', year: 1989 },
    tagline: 'Click grid segments to trace one closed ink loop satisfying every cell number.',
    games: { a: '4×4 Loop', b: 'Frame Loop' },
    how: [
        'Click between adjacent dots to draw or erase an ink edge.',
        'Each number tells you how many of its 4 surrounding sides belong to the loop.',
        'Form a single closed loop with zero crossings or loose ends!',
    ],
    controls: 'Click any horizontal or vertical segment to toggle ink.',
    about: 'A graph-paper take on Nikoli’s 1989 Slitherlink loop puzzle.',
    create({ mode = 'a' } = {}) {
        const p = PUZZLES[mode === 'b' ? 'b' : 'a'];
        const h = Array.from({ length: p.n + 1 }, () => Array(p.n).fill(0));
        const v = Array.from({ length: p.n }, () => Array(p.n + 1).fill(0));

        const state = {
            n: p.n,
            clues: p.clues,
            h, v,
            score: 0,
            over: false,
            message: 'Click grid segments to form a single closed loop.',
            get scoreLabel() { return 'Score'; },
            get roundLabel() {
                let edges = 0;
                for (const row of this.h) for (const x of row) edges += x;
                for (const row of this.v) for (const x of row) edges += x;
                return `${edges} lines`;
            },
            cellCount(r, c) {
                return this.h[r][c] + this.h[r + 1][c] + this.v[r][c] + this.v[r][c + 1];
            },
            isSingleLoop() {
                const adj = new Map();
                const add = (a, b) => {
                    if (!adj.has(a)) adj.set(a, []);
                    adj.get(a).push(b);
                };
                for (let r = 0; r <= this.n; r++) for (let c = 0; c < this.n; c++) if (this.h[r][c]) { add(`${r},${c}`, `${r},${c + 1}`); add(`${r},${c + 1}`, `${r},${c}`); }
                for (let r = 0; r < this.n; r++) for (let c = 0; c <= this.n; c++) if (this.v[r][c]) { add(`${r},${c}`, `${r + 1},${c}`); add(`${r + 1},${c}`, `${r},${c}`); }
                if (!adj.size) return false;
                for (const list of adj.values()) if (list.length !== 2) return false;
                const start = adj.keys().next().value;
                const seen = new Set([start]);
                const q = [start];
                while (q.length) {
                    const cur = q.shift();
                    for (const nx of adj.get(cur)) if (!seen.has(nx)) { seen.add(nx); q.push(nx); }
                }
                return seen.size === adj.size;
            },
            check() {
                const cluesOk = this.clues.every((row, r) => row.every((cl, c) => cl === null || this.cellCount(r, c) === cl));
                if (cluesOk && this.isSingleLoop()) {
                    this.over = true;
                    this.score = 260;
                    this.message = 'Closed loop complete! +260';
                }
            },
            toggleH(r, c) { if (this.over) return false; this.h[r][c] ^= 1; this.check(); return true; },
            toggleV(r, c) { if (this.over) return false; this.v[r][c] ^= 1; this.check(); return true; },
            hint() {
                if (this.over) return false;
                for (let r = 0; r <= this.n; r++) for (let c = 0; c < this.n; c++) {
                    if (this.h[r][c] !== p.solH[r][c]) { this.h[r][c] = p.solH[r][c]; this.message = 'Hint toggled a horizontal line.'; this.check(); return true; }
                }
                for (let r = 0; r < this.n; r++) for (let c = 0; c <= this.n; c++) {
                    if (this.v[r][c] !== p.solV[r][c]) { this.v[r][c] = p.solV[r][c]; this.message = 'Hint toggled a vertical line.'; this.check(); return true; }
                }
                return false;
            },
            mount(el, { onChange, beep }) {
                const cell = 72, pad = 42;
                const sz = pad * 2 + this.n * cell;
                const ns = 'http://www.w3.org/2000/svg';
                const mk = (tag, attrs = {}) => {
                    const n = document.createElementNS(ns, tag);
                    for (const [k, v] of Object.entries(attrs)) n.setAttribute(k, String(v));
                    return n;
                };
                el.innerHTML = '';
                const svg = mk('svg', { viewBox: `0 0 ${sz} ${sz}`, width: sz, height: sz });

                // Clues
                for (let r = 0; r < this.n; r++) for (let c = 0; c < this.n; c++) {
                    const cl = this.clues[r][c];
                    if (cl === null) continue;
                    const cnt = this.cellCount(r, c);
                    const col = cnt === cl ? '#15803d' : cnt > cl ? '#b42318' : '#1e3252';
                    const txt = mk('text', { x: pad + (c + 0.5) * cell, y: pad + (r + 0.5) * cell + 8, 'text-anchor': 'middle', fill: col, 'font-size': 26, 'font-weight': 800, 'font-family': 'Georgia, serif' });
                    txt.textContent = String(cl);
                    svg.appendChild(txt);
                }
                // Horizontal segments
                for (let r = 0; r <= this.n; r++) for (let c = 0; c < this.n; c++) {
                    const x1 = pad + c * cell, y1 = pad + r * cell, x2 = x1 + cell;
                    const on = this.h[r][c];
                    const g = mk('g', { style: 'cursor:pointer' });
                    g.appendChild(mk('line', { x1, y1, x2, y2: y1, stroke: 'transparent', 'stroke-width': 22 }));
                    g.appendChild(mk('line', { x1, y1, x2, y2: y1, stroke: on ? '#1e3252' : 'rgba(30,50,82,0.18)', 'stroke-width': on ? 6 : 2, 'stroke-linecap': 'round' }));
                    g.addEventListener('click', () => { if (this.toggleH(r, c)) { beep(this.over ? 880 : 480, 0.04); onChange(); } });
                    svg.appendChild(g);
                }
                // Vertical segments
                for (let r = 0; r < this.n; r++) for (let c = 0; c <= this.n; c++) {
                    const x1 = pad + c * cell, y1 = pad + r * cell, y2 = y1 + cell;
                    const on = this.v[r][c];
                    const g = mk('g', { style: 'cursor:pointer' });
                    g.appendChild(mk('line', { x1, y1, x2: x1, y2, stroke: 'transparent', 'stroke-width': 22 }));
                    g.appendChild(mk('line', { x1, y1, x2: x1, y2, stroke: on ? '#1e3252' : 'rgba(30,50,82,0.18)', 'stroke-width': on ? 6 : 2, 'stroke-linecap': 'round' }));
                    g.addEventListener('click', () => { if (this.toggleV(r, c)) { beep(this.over ? 880 : 480, 0.04); onChange(); } });
                    svg.appendChild(g);
                }
                // Dots
                for (let r = 0; r <= this.n; r++) for (let c = 0; c <= this.n; c++) {
                    svg.appendChild(mk('circle', { cx: pad + c * cell, cy: pad + r * cell, r: 4.5, fill: '#1e3252' }));
                }
                el.appendChild(svg);
            },
        };
        return state;
    },
};
