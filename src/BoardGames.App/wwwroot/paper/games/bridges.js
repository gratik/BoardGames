// Bridges / Hashiwokakero (#165): Connect islands with 1 or 2 ink bridges into one graph.
const PUZZLES = {
    a: {
        size: 5,
        islands: [
            { id: 0, x: 0, y: 0, v: 2 },
            { id: 1, x: 2, y: 0, v: 3 },
            { id: 2, x: 4, y: 0, v: 2 },
            { id: 3, x: 0, y: 2, v: 2 },
            { id: 4, x: 2, y: 2, v: 4 },
            { id: 5, x: 4, y: 2, v: 2 },
            { id: 6, x: 2, y: 4, v: 1 },
        ],
        edges: [
            { a: 0, b: 1, sol: 1 },
            { a: 1, b: 2, sol: 1 },
            { a: 0, b: 3, sol: 1 },
            { a: 1, b: 4, sol: 1 },
            { a: 2, b: 5, sol: 1 },
            { a: 3, b: 4, sol: 1 },
            { a: 4, b: 5, sol: 1 },
            { a: 4, b: 6, sol: 1 },
        ],
    },
    b: {
        size: 6,
        islands: [
            { id: 0, x: 0, y: 0, v: 3 },
            { id: 1, x: 3, y: 0, v: 4 },
            { id: 2, x: 5, y: 0, v: 2 },
            { id: 3, x: 0, y: 2, v: 3 },
            { id: 4, x: 3, y: 2, v: 5 },
            { id: 5, x: 5, y: 2, v: 2 },
            { id: 6, x: 0, y: 5, v: 1 },
            { id: 7, x: 3, y: 5, v: 2 },
        ],
        edges: [
            { a: 0, b: 1, sol: 2 },
            { a: 1, b: 2, sol: 1 },
            { a: 0, b: 3, sol: 1 },
            { a: 1, b: 4, sol: 1 },
            { a: 2, b: 5, sol: 1 },
            { a: 3, b: 4, sol: 2 },
            { a: 4, b: 5, sol: 1 },
            { a: 4, b: 7, sol: 1 },
            { a: 6, b: 7, sol: 1 },
        ],
    },
};

export const GAME = {
    id: 'bridges',
    name: 'Bridges (Hashi)',
    like: { name: 'Hashiwokakero', year: 1990 },
    tagline: 'Link numbered islands with single or double bridges until every island matches in one network.',
    games: { a: '5×5 Quick', b: '6×6 Classic' },
    how: [
        'Click the dashed corridor between any two islands to cycle 0 → 1 → 2 bridges.',
        'Each island number tells you the exact total bridges connected to it.',
        'All islands must turn green and form a single connected graph!',
    ],
    controls: 'Click between orthogonal islands to draw single or double bridges.',
    about: 'A clean parchment tribute to Nikoli’s 1990 Hashiwokakero puzzle.',
    create({ mode = 'a' } = {}) {
        const p = PUZZLES[mode === 'b' ? 'b' : 'a'];
        const counts = p.edges.map(() => 0);

        const state = {
            puzzle: p,
            counts,
            score: 0,
            over: false,
            message: 'Click dashed spans between islands to draw bridges.',
            get scoreLabel() { return 'Score'; },
            get roundLabel() {
                const done = this.puzzle.islands.filter((isl) => this.deg(isl.id) === isl.v).length;
                return `${done}/${this.puzzle.islands.length} OK`;
            },
            deg(id) {
                let s = 0;
                this.puzzle.edges.forEach((e, i) => { if (e.a === id || e.b === id) s += this.counts[i]; });
                return s;
            },
            connected() {
                const seen = new Set([0]);
                const q = [0];
                while (q.length) {
                    const cur = q.shift();
                    this.puzzle.edges.forEach((e, i) => {
                        if (!this.counts[i]) return;
                        if (e.a === cur && !seen.has(e.b)) { seen.add(e.b); q.push(e.b); }
                        if (e.b === cur && !seen.has(e.a)) { seen.add(e.a); q.push(e.a); }
                    });
                }
                return seen.size === this.puzzle.islands.length;
            },
            check() {
                const exact = this.puzzle.islands.every((isl) => this.deg(isl.id) === isl.v);
                if (exact && this.connected()) {
                    this.over = true;
                    this.score = mode === 'b' ? 350 : 220;
                    this.message = `Solved! Every island connected! +${this.score}`;
                }
            },
            cycleEdge(i) {
                if (this.over) return false;
                this.counts[i] = (this.counts[i] + 1) % 3;
                this.check();
                return true;
            },
            hint() {
                if (this.over) return false;
                const idx = this.puzzle.edges.findIndex((e, i) => this.counts[i] !== e.sol);
                if (idx < 0) return false;
                this.counts[idx] = this.puzzle.edges[idx].sol;
                this.message = 'Hint placed a bridge span!';
                this.check();
                return true;
            },
            mount(el, { onChange, beep }) {
                const step = 68, pad = 44;
                const sz = pad * 2 + (this.puzzle.size - 1) * step;
                const pos = (isl) => [pad + isl.x * step, pad + isl.y * step];
                const ns = 'http://www.w3.org/2000/svg';
                const mk = (tag, attrs = {}) => {
                    const n = document.createElementNS(ns, tag);
                    for (const [k, v] of Object.entries(attrs)) n.setAttribute(k, String(v));
                    return n;
                };
                el.innerHTML = '';
                const svg = mk('svg', { viewBox: `0 0 ${sz} ${sz}`, width: sz, height: sz });

                this.puzzle.edges.forEach((e, idx) => {
                    const ia = this.puzzle.islands[e.a], ib = this.puzzle.islands[e.b];
                    const [x1, y1] = pos(ia), [x2, y2] = pos(ib);
                    const c = this.counts[idx];
                    const g = mk('g', { style: 'cursor:pointer' });
                    // Wide invisible click target
                    g.appendChild(mk('line', { x1, y1, x2, y2, stroke: 'transparent', 'stroke-width': 24 }));
                    if (c === 0) {
                        g.appendChild(mk('line', { x1, y1, x2, y2, stroke: 'rgba(30,50,82,0.22)', 'stroke-width': 2, 'stroke-dasharray': '5 6' }));
                    } else if (c === 1) {
                        g.appendChild(mk('line', { x1, y1, x2, y2, stroke: '#1e3252', 'stroke-width': 4 }));
                    } else {
                        const dx = y1 === y2 ? 0 : 5, dy = y1 === y2 ? 5 : 0;
                        g.appendChild(mk('line', { x1: x1 - dx, y1: y1 - dy, x2: x2 - dx, y2: y2 - dy, stroke: '#1e3252', 'stroke-width': 3.5 }));
                        g.appendChild(mk('line', { x1: x1 + dx, y1: y1 + dy, x2: x2 + dx, y2: y2 + dy, stroke: '#1e3252', 'stroke-width': 3.5 }));
                    }
                    g.addEventListener('click', () => { if (this.cycleEdge(idx)) { beep(this.over ? 880 : 540, 0.05); onChange(); } });
                    svg.appendChild(g);
                });

                for (const isl of this.puzzle.islands) {
                    const [cx, cy] = pos(isl);
                    const d = this.deg(isl.id);
                    const fill = d === isl.v ? '#dcfce7' : d > isl.v ? '#fee2e2' : '#fffef8';
                    const stroke = d === isl.v ? '#15803d' : d > isl.v ? '#b42318' : '#1e3252';
                    svg.appendChild(mk('circle', { cx, cy, r: 21, fill, stroke, 'stroke-width': 2.8 }));
                    const txt = mk('text', { x: cx, y: cy + 6, 'text-anchor': 'middle', fill: stroke, 'font-size': 19, 'font-weight': 800, 'font-family': 'Georgia, serif' });
                    txt.textContent = String(isl.v);
                    svg.appendChild(txt);
                }
                el.appendChild(svg);
            },
        };
        return state;
    },
};
