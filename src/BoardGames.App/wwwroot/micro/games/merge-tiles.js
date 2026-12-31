// Doubles 2048 (#223): Sliding power-of-two number-merge puzzle on a 4x4 phosphor grid.
const PAL = { 0: '#1b2f20', 2: '#dcfce7', 4: '#bbf7d0', 8: '#fde68a', 16: '#fcd34d', 32: '#fb923c', 64: '#f87171', 128: '#38bdf8', 256: '#60a5fa', 512: '#c084fc', 1024: '#f472b6', 2048: '#facc15' };

function slideLine(arr) {
    const nz = arr.filter((x) => x > 0);
    let gained = 0;
    const out = [];
    for (let i = 0; i < nz.length; i++) {
        if (nz[i] === nz[i + 1]) {
            const v = nz[i] * 2;
            out.push(v); gained += v; i++;
        } else {
            out.push(nz[i]);
        }
    }
    while (out.length < 4) out.push(0);
    return { out, gained };
}

export const GAME = {
    id: 'merge-tiles',
    name: 'Doubles 2048',
    like: { name: '2048', year: 2014 },
    tagline: 'Slide matching numbered tiles together to double up toward the gleaming 2048 block.',
    games: { a: 'Standard', b: 'Start w/ 8' },
    how: [
        'Use arrow keys or the 4 directional pad buttons to slide all tiles at once.',
        'Two identical numbers touching along the slide merge into double their value!',
        'Reach 2048 (or push as high as possible before the grid fills up).',
    ],
    controls: '← / ↑ / ↓ / → (or pad buttons) slides all tiles.',
    about: 'A crisp phosphor adaptation of Gabriele Cirulli’s classic 2014 merge game.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const grid = Array.from({ length: 4 }, () => Array(4).fill(0));
        const spawn = () => {
            const empty = [];
            for (let r = 0; r < 4; r++) for (let c = 0; c < 4; c++) if (!grid[r][c]) empty.push([r, c]);
            if (!empty.length) return;
            const [r, c] = empty[Math.floor(rng() * empty.length)];
            grid[r][c] = rng() < 0.85 ? 2 : 4;
        };
        spawn();
        if (mode === 'b') grid[0][0] = 8;
        else spawn();

        return {
            grid, score: 0, over: false,
            message: 'Slide matching tiles together to double them!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Max ${Math.max(...this.grid.flat())}`; },
            key(dir) {
                if (this.over) return false;
                let changed = false;
                const before = JSON.stringify(this.grid);
                if (dir === 'left' || dir === 'right') {
                    for (let r = 0; r < 4; r++) {
                        const row = dir === 'right' ? [...this.grid[r]].reverse() : this.grid[r];
                        const { out, gained } = slideLine(row);
                        this.grid[r] = dir === 'right' ? out.reverse() : out;
                        this.score += gained;
                    }
                } else if (dir === 'up' || dir === 'down') {
                    for (let c = 0; c < 4; c++) {
                        const col = [0, 1, 2, 3].map((r) => this.grid[r][c]);
                        const { out, gained } = slideLine(dir === 'down' ? [...col].reverse() : col);
                        const fin = dir === 'down' ? out.reverse() : out;
                        for (let r = 0; r < 4; r++) this.grid[r][c] = fin[r];
                        this.score += gained;
                    }
                }
                changed = JSON.stringify(this.grid) !== before;
                if (changed) spawn();
                return changed;
            },
            mount(el) {
                el.innerHTML = '';
                const g = document.createElement('div');
                g.className = 'm2-grid';
                for (let r = 0; r < 4; r++) for (let c = 0; c < 4; c++) {
                    const v = this.grid[r][c];
                    const d = document.createElement('div');
                    d.className = 'm2-cell';
                    d.style.background = PAL[v] ?? '#facc15';
                    d.textContent = v ? String(v) : '';
                    g.appendChild(d);
                }
                el.appendChild(g);
            },
        };
    },
};
