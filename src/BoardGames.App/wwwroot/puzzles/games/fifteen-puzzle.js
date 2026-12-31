// Slide 15 (#216): Classic brass sliding tile puzzle (8-tile 3x3 & 15-tile 4x4).
export const GAME = {
    id: 'fifteen-puzzle',
    name: 'Slide 15',
    like: { name: '15-Puzzle', year: 1880 },
    tagline: 'Slide numbered brass tiles into order from 1 to 15 using a single open space.',
    games: { a: '3×3 (8-Tile)', b: '4×4 (15-Tile)' },
    how: [
        'Click any brass tile adjacent to the empty recessed space to slide it.',
        'Arrange tiles in ascending order left-to-right, top-to-bottom, leaving the gap last.',
        'Generated with legal sliding moves so every board is 100% solvable!',
    ],
    controls: 'Click tiles adjacent to the empty slot to slide them.',
    about: 'A brushed-brass homage to Noyes Chapman’s 1880 sliding puzzle craze.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const n = mode === 'b' ? 4 : 3;
        const total = n * n;
        const tiles = Array.from({ length: total }, (_, i) => (i + 1) % total);
        let empty = total - 1;
        const swaps = n === 4 ? 50 : 28;
        for (let i = 0; i < swaps; i++) {
            const er = Math.floor(empty / n), ec = empty % n;
            const opts = [];
            for (const [dr, dc] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
                const nr = er + dr, nc = ec + dc;
                if (nr >= 0 && nr < n && nc >= 0 && nc < n) opts.push(nr * n + nc);
            }
            const pick = opts[Math.floor(rng() * opts.length)];
            [tiles[empty], tiles[pick]] = [tiles[pick], tiles[empty]];
            empty = pick;
        }

        return {
            n, tiles, empty, moves: 0, score: 0, over: false,
            message: 'Slide numbered brass tiles into order!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Moves ${this.moves}`; },
            slide(idx) {
                if (this.over) return false;
                const er = Math.floor(this.empty / n), ec = this.empty % n;
                const r = Math.floor(idx / n), c = idx % n;
                if (Math.abs(er - r) + Math.abs(ec - c) !== 1) return false;
                [this.tiles[this.empty], this.tiles[idx]] = [this.tiles[idx], this.tiles[this.empty]];
                this.empty = idx;
                this.moves++;
                if (this.tiles.every((v, i) => v === (i + 1) % total)) {
                    this.over = true;
                    this.score = Math.max(100, 500 - this.moves * 4);
                    this.message = `Solved in ${this.moves} moves! +${this.score}`;
                }
                return true;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 's15-grid';
                wrap.style.gridTemplateColumns = `repeat(${this.n}, 64px)`;
                this.tiles.forEach((v, i) => {
                    const b = document.createElement('button');
                    b.type = 'button';
                    b.className = `s15-tile${v === 0 ? ' is-empty' : ''}`;
                    b.textContent = v === 0 ? '' : String(v);
                    b.addEventListener('click', () => { if (this.slide(i)) { beep(this.over ? 880 : 480, 0.04); onChange(); } });
                    wrap.appendChild(b);
                });
                el.appendChild(wrap);
            },
        };
    },
};
