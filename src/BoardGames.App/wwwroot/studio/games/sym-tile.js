// Sym Tile (#282): Mirror the left half of a 4x4 tile onto the right half.
const LEFT_PATTERNS = [
    [1,0, 1,1, 0,1, 1,0],
    [0,1, 1,1, 1,0, 1,1],
    [1,1, 0,1, 0,1, 1,1],
];

export const GAME = {
    id: 'sym-tile',
    name: 'Sym Tile',
    like: { name: 'Mirror Symmetry Blocks', year: 1979 },
    tagline: 'Mirror the glowing left-half pattern across the center axis to complete each Bauhaus tile!',
    games: { a: '2 Tiles', b: 'All 3 Tiles' },
    how: [
        'Columns 1–2 show the fixed gold reference pattern.',
        'Click squares on Columns 3–4 to paint its exact mirror reflection across the center!',
        'Complete every symmetric tile for +250 points.',
    ],
    controls: 'Click squares on the right-hand half (cols 3–4) to toggle cyan.',
    about: 'A geometric symmetry puzzle inspired by classic Bauhaus tilework.',
    create({ mode = 'a' } = {}) {
        const list = mode === 'b' ? LEFT_PATTERNS : LEFT_PATTERNS.slice(0, 2);
        return {
            list, idx: 0, right: Array(8).fill(0), score: 0, over: false,
            message: 'Mirror the left gold pattern onto the right side!',
            get left() { return this.list[Math.min(this.idx, this.list.length - 1)]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.list.length)}/${this.list.length}`; },
            toggle(r, rc) { // rc = 0 (col 2, mirrors col 1) or rc = 1 (col 3, mirrors col 0)
                if (this.over) return false;
                const k = r * 2 + rc;
                this.right[k] ^= 1;
                const ok = this.right.every((v, idx) => {
                    const row = Math.floor(idx / 2), c = idx % 2;
                    return v === this.left[row * 2 + (1 - c)];
                });
                if (ok) {
                    this.score += 250; this.idx++;
                    if (this.idx >= this.list.length) {
                        this.over = true; this.message = `Perfect symmetry! Score ${this.score}`;
                    } else {
                        this.right = Array(8).fill(0);
                        this.message = 'MIRRORED! Next tile loaded!';
                    }
                    return true;
                }
                return false;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const g = document.createElement('div'); g.className = 'st-grid';
                g.style.gridTemplateColumns = 'repeat(4, 48px)';
                for (let r = 0; r < 4; r++) {
                    for (let c = 0; c < 4; c++) {
                        const b = document.createElement('button'); b.type = 'button';
                        b.className = 'st-cell';
                        b.style.width = '48px'; b.style.height = '48px';
                        if (c < 2) {
                            b.disabled = true;
                            if (this.left[r * 2 + c]) { b.style.background = '#facc15'; b.style.borderColor = '#fef08a'; }
                        } else {
                            const rc = c - 2;
                            if (this.right[r * 2 + rc]) b.classList.add('is-on');
                            b.addEventListener('click', () => { beep(this.toggle(r, rc) ? 880 : 520, 0.04); onChange(); redraw(); });
                        }
                        g.appendChild(b);
                    }
                }
                el.appendChild(g);
            },
        };
    },
};
