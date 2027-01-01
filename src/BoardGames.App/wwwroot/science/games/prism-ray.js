// Prism Ray (#241): Rotate optical mirrors on a 5x5 bench to steer a laser into the detector.
function traceBeam(src, mirrors) {
    let [r, c, d] = src;
    const lit = new Set([`${r},${c}`]);
    const dirs = { R: [0, 1], L: [0, -1], D: [1, 0], U: [-1, 0] };
    const slash = { R: 'U', U: 'R', L: 'D', D: 'L' };     // '/'
    const bslash = { R: 'D', D: 'R', L: 'U', U: 'L' };    // '\'
    for (let step = 0; step < 30; step++) {
        const [dr, dc] = dirs[d];
        r += dr; c += dc;
        if (r < 0 || r >= 5 || c < 0 || c >= 5) break;
        const key = `${r},${c}`;
        lit.add(key);
        const m = mirrors[key];
        if (m === '/') d = slash[d];
        else if (m === '\\') d = bslash[d];
    }
    return lit;
}

export const GAME = {
    id: 'prism-ray',
    name: 'Prism Ray',
    like: { name: 'Optical Laser Bench', year: 1993 },
    tagline: 'Rotate angled glass mirrors to bounce the phosphor laser straight into the emerald sensor!',
    games: { a: 'Bench A', b: 'Bench B' },
    how: [
        'Yellow ▶ emits a horizontal laser beam across the 5×5 optical bench.',
        'Click any angled mirror tile (/ or \\) to flip it 90° and redirect the light.',
        'Light up the green ◎ detector tile to complete the circuit!',
    ],
    controls: 'Click mirror tiles to toggle / and \\ orientation.',
    about: 'A pocket optics bench inspired by school-lab reflection puzzles.',
    create({ mode = 'a' } = {}) {
        const p = mode === 'b' ? {
            src: [0, 0, 'R'], dst: [4, 4],
            mirrors: { '0,4': '/', '2,4': '/', '2,2': '\\', '4,2': '/' },
        } : {
            src: [0, 0, 'R'], dst: [4, 4],
            mirrors: { '0,2': '/', '2,2': '/', '2,4': '/' },
        };
        const mirrors = { ...p.mirrors };
        return {
            src: p.src, dst: p.dst, mirrors,
            score: 0, moves: 0, over: false,
            message: 'Click mirrors to steer the laser into ◎!',
            get lit() { return traceBeam(this.src, this.mirrors); },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Turns ${this.moves}`; },
            flip(r, c) {
                const k = `${r},${c}`;
                if (!(k in this.mirrors) || this.over) return false;
                this.mirrors[k] = this.mirrors[k] === '/' ? '\\' : '/';
                this.moves++;
                const hit = this.lit.has(`${this.dst[0]},${this.dst[1]}`);
                if (hit) {
                    this.over = true;
                    this.score = Math.max(100, 400 - this.moves * 30);
                    this.message = `SENSOR LIT! Solved in ${this.moves} flips (+${this.score})`;
                }
                return hit;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const lit = this.lit;
                const grid = document.createElement('div');
                grid.className = 'sc-mirror-grid';
                for (let r = 0; r < 5; r++) {
                    for (let c = 0; c < 5; c++) {
                        const k = `${r},${c}`;
                        const isSrc = r === this.src[0] && c === this.src[1];
                        const isDst = r === this.dst[0] && c === this.dst[1];
                        const b = document.createElement('button');
                        b.type = 'button';
                        b.className = `sc-cell${lit.has(k) ? ' is-lit' : ''}${isSrc ? ' is-src' : ''}${isDst ? ' is-dst' : ''}`;
                        b.textContent = isSrc ? '▶' : isDst ? '◎' : (this.mirrors[k] || (lit.has(k) ? '·' : ''));
                        b.addEventListener('click', () => {
                            if (k in this.mirrors) {
                                const hit = this.flip(r, c);
                                beep(hit ? 920 : 520, 0.05);
                                onChange(); redraw();
                            }
                        });
                        grid.appendChild(b);
                    }
                }
                el.appendChild(grid);
            },
        };
    },
};
