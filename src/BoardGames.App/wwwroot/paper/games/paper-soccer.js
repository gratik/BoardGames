// Paper Soccer (#164): Classic graph-paper pitch with corner goals & rebound bonus turns.
const W = 8, H = 10; // 8x10 squares => 9x11 grid vertices (x:0..8, y:0..10)
const GOAL_L = 3, GOAL_R = 5;

function edgeKey(x1, y1, x2, y2) {
    if (x1 > x2 || (x1 === x2 && y1 > y2)) return `${x2},${y2}-${x1},${y1}`;
    return `${x1},${y1}-${x2},${y2}`;
}

export const GAME = {
    id: 'paper-soccer',
    name: 'Paper Soccer',
    like: { name: 'Paper Soccer', year: 1995 },
    tagline: 'Draw ball passes across graph paper — rebound off walls and lines to keep your turn!',
    games: { a: 'vs AI', b: '2P Local' },
    how: [
        'Click any adjacent highlighted dot to kick the ball one step in ink.',
        'Land on a previously visited dot or perimeter wall to earn a free rebound bounce!',
        'Score in the opponent’s top goal (or force them into a dead end with no exits) to win.',
    ],
    controls: 'Click any adjacent glowing dot around the ball to kick.',
    about: 'A fountain-pen digital version of the beloved school-notebook game.',
    create({ mode = 'a' } = {}) {
        const vsAi = mode === 'a';
        const used = new Set();
        const visited = new Set(['4,5']);
        const history = [[4, 5]];

        // Perimeter border edges (leaving open goals at y=0 and y=H between x=GOAL_L..GOAL_R)
        for (let x = 0; x < W; x++) {
            if (x < GOAL_L || x >= GOAL_R) {
                used.add(edgeKey(x, 0, x + 1, 0));
                used.add(edgeKey(x, H, x + 1, H));
            }
        }
        for (let y = 0; y < H; y++) {
            used.add(edgeKey(0, y, 0, y + 1));
            used.add(edgeKey(W, y, W, y + 1));
        }
        for (let x = 0; x <= W; x++) {
            visited.add(`${x},0`);
            visited.add(`${x},${H}`);
        }
        for (let y = 0; y <= H; y++) {
            visited.add(`0,${y}`);
            visited.add(`${W},${y}`);
        }

        const state = {
            x: 4, y: 5,
            turn: 1, // 1 = Blue (aims UP to y=-1), 2 = Red (aims DOWN to y=H+1)
            vsAi,
            over: false,
            score: 0,
            turns: 1,
            message: 'Blue to kick — aim for the top goal!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return this.turn === 1 ? 'Blue ▲' : 'Red ▼'; },
            used,
            visited,
            history,
            legal() {
                if (this.over) return [];
                const out = [];
                for (let dx = -1; dx <= 1; dx++) {
                    for (let dy = -1; dy <= 1; dy++) {
                        if (!dx && !dy) continue;
                        const nx = this.x + dx, ny = this.y + dy;
                        // Allow entering goal mouth
                        const inTopGoal = ny === -1 && nx > GOAL_L && nx < GOAL_R && this.y === 0;
                        const inBotGoal = ny === H + 1 && nx > GOAL_L && nx < GOAL_R && this.y === H;
                        if (inTopGoal || inBotGoal) {
                            out.push([nx, ny]);
                            continue;
                        }
                        if (nx < 0 || nx > W || ny < 0 || ny > H) continue;
                        // Cannot move directly across open goal post wall? Allowed inside pitch.
                        if (!this.used.has(edgeKey(this.x, this.y, nx, ny))) out.push([nx, ny]);
                    }
                }
                return out;
            },
            move(nx, ny) {
                if (this.over) return false;
                const ok = this.legal().some(([lx, ly]) => lx === nx && ly === ny);
                if (!ok) return false;
                this.used.add(edgeKey(this.x, this.y, nx, ny));
                this.x = nx; this.y = ny;
                this.history.push([nx, ny]);
                this.turns++;
                if (ny === -1) {
                    this.over = true;
                    this.score = Math.max(100, 300 - this.turns * 3);
                    this.message = 'GOAL! Blue wins!';
                    return true;
                }
                if (ny === H + 1) {
                    this.over = true;
                    this.score = this.vsAi ? 0 : Math.max(100, 300 - this.turns * 3);
                    this.message = 'GOAL! Red wins!';
                    return true;
                }
                const bounce = this.visited.has(`${nx},${ny}`);
                this.visited.add(`${nx},${ny}`);
                if (!bounce) this.turn = this.turn === 1 ? 2 : 1;
                if (this.legal().length === 0) {
                    this.over = true;
                    const winner = this.turn === 1 ? 'Red' : 'Blue';
                    this.score = winner === 'Blue' ? 150 : 0;
                    this.message = `Blocked! ${winner} wins!`;
                    return true;
                }
                this.message = bounce
                    ? `Bounce! ${this.turn === 1 ? 'Blue' : 'Red'} kicks again!`
                    : `${this.turn === 1 ? 'Blue ▲' : 'Red ▼'} to kick.`;
                return true;
            },
            aiMove() {
                if (!this.vsAi || this.over || this.turn !== 2) return false;
                const opts = this.legal();
                if (!opts.length) return false;
                // Greedy toward bottom goal (y=H+1, x=4) with tiny bounce preference
                opts.sort((a, b) => {
                    const sa = a[1] * 3 - Math.abs(a[0] - 4) + (this.visited.has(`${a[0]},${a[1]}`) ? 0.6 : 0);
                    const sb = b[1] * 3 - Math.abs(b[0] - 4) + (this.visited.has(`${b[0]},${b[1]}`) ? 0.6 : 0);
                    return sb - sa;
                });
                return this.move(opts[0][0], opts[0][1]);
            },
            mount(el, { onChange, beep }) {
                const cell = 38, padX = 48, padY = 48;
                const svgW = padX * 2 + W * cell, svgH = padY * 2 + H * cell;
                const pt = (x, y) => [padX + x * cell, padY + y * cell];
                const ns = 'http://www.w3.org/2000/svg';
                const mk = (tag, attrs = {}) => {
                    const n = document.createElementNS(ns, tag);
                    for (const [k, v] of Object.entries(attrs)) n.setAttribute(k, String(v));
                    return n;
                };
                el.innerHTML = '';
                const svg = mk('svg', { viewBox: `0 0 ${svgW} ${svgH}`, width: svgW, height: svgH });

                // Goal boxes
                const [gx, gy] = pt(GOAL_L, -0.75);
                svg.appendChild(mk('rect', { x: gx, y: gy, width: (GOAL_R - GOAL_L) * cell, height: 0.75 * cell, fill: 'rgba(37,99,235,0.12)', stroke: '#2563eb', 'stroke-width': 2.5 }));
                const [bx, by] = pt(GOAL_L, H);
                svg.appendChild(mk('rect', { x: bx, y: by, width: (GOAL_R - GOAL_L) * cell, height: 0.75 * cell, fill: 'rgba(180,35,24,0.12)', stroke: '#b42318', 'stroke-width': 2.5 }));

                // Pitch outline
                svg.appendChild(mk('rect', { x: padX, y: padY, width: W * cell, height: H * cell, fill: 'none', stroke: '#1e3252', 'stroke-width': 3 }));
                // Center line & circle
                svg.appendChild(mk('line', { x1: padX, y1: padY + (H / 2) * cell, x2: padX + W * cell, y2: padY + (H / 2) * cell, stroke: 'rgba(30,50,82,0.28)', 'stroke-width': 1.5, 'stroke-dasharray': '5 4' }));
                svg.appendChild(mk('circle', { cx: padX + (W / 2) * cell, cy: padY + (H / 2) * cell, r: cell * 1.1, fill: 'none', stroke: 'rgba(30,50,82,0.28)', 'stroke-width': 1.5 }));

                // Drawn ball path
                for (let i = 1; i < this.history.length; i++) {
                    const [x1, y1] = pt(...this.history[i - 1]);
                    const [x2, y2] = pt(...this.history[i]);
                    svg.appendChild(mk('line', { x1, y1, x2, y2, stroke: '#1e3252', 'stroke-width': 3.2, 'stroke-linecap': 'round' }));
                }

                // Legal target dots
                for (const [lx, ly] of this.legal()) {
                    const [cx, cy] = pt(lx, ly);
                    const dot = mk('circle', {
                        cx, cy, r: 9,
                        fill: this.turn === 1 ? 'rgba(37,99,235,0.24)' : 'rgba(180,35,24,0.24)',
                        stroke: this.turn === 1 ? '#2563eb' : '#b42318',
                        'stroke-width': 2,
                        style: 'cursor:pointer',
                    });
                    dot.addEventListener('click', () => {
                        if (this.move(lx, ly)) {
                            beep(this.over ? 880 : 520, 0.05);
                            onChange();
                            if (this.vsAi && !this.over && this.turn === 2) {
                                setTimeout(() => {
                                    let guard = 10;
                                    while (!this.over && this.turn === 2 && guard-- > 0) this.aiMove();
                                    onChange();
                                }, 260);
                            }
                        }
                    });
                    svg.appendChild(dot);
                }

                // Ball position
                const [curX, curY] = pt(this.x, this.y);
                svg.appendChild(mk('circle', { cx: curX, cy: curY, r: 7.5, fill: this.turn === 1 ? '#2563eb' : '#b42318', stroke: '#fff', 'stroke-width': 2 }));
                el.appendChild(svg);
            },
        };
        return state;
    },
};
