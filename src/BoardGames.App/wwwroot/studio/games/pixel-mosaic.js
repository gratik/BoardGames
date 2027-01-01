// Pixel Mosaic (#279): Copy a glowing 5x5 retro pixel icon onto your board.
const PATTERNS = [
    { name: 'Heart', bits: [0,1,0,1,0, 1,1,1,1,1, 1,1,1,1,1, 0,1,1,1,0, 0,0,1,0,0] },
    { name: 'Star', bits: [0,0,1,0,0, 0,1,1,1,0, 1,1,1,1,1, 0,1,1,1,0, 1,0,0,0,1] },
    { name: 'Crown', bits: [1,0,1,0,1, 1,1,1,1,1, 1,1,1,1,1, 1,1,1,1,1, 0,0,0,0,0] },
];

export const GAME = {
    id: 'pixel-mosaic',
    name: 'Pixel Mosaic',
    like: { name: 'Pixel Sprite Copying Board', year: 1983 },
    tagline: 'Recreate the glowing 5×5 sprite swatch tile by tile across the backlit studio grid!',
    games: { a: 'Heart & Star', b: 'All 3 Sprites' },
    how: [
        'Compare the miniature glowing target sprite on the left with your 5×5 grid.',
        'Click squares to toggle phosphor cyan tiles ON or OFF until both match 100%!',
        'Completing each sprite earns +250 studio points.',
    ],
    controls: 'Click squares on the right-hand 5×5 grid to toggle pixels.',
    about: 'A cozy tribute to 8-bit graph-paper sprite editors.',
    create({ mode = 'a' } = {}) {
        const list = mode === 'b' ? PATTERNS : PATTERNS.slice(0, 2);
        return {
            list, idx: 0, board: Array(25).fill(0), score: 0, over: false,
            message: `Copy the ${list[0].name} sprite onto the right grid!`,
            get target() { return this.list[Math.min(this.idx, this.list.length - 1)]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.list.length)}/${this.list.length}`; },
            toggle(i) {
                if (this.over) return false;
                this.board[i] ^= 1;
                if (this.board.every((v, k) => v === this.target.bits[k])) {
                    this.score += 250; this.idx++;
                    if (this.idx >= this.list.length) {
                        this.over = true; this.message = `Gallery complete! Final score: ${this.score}`;
                    } else {
                        this.board = Array(25).fill(0);
                        this.message = `MATCHED! Next: ${this.target.name}`;
                    }
                    return true;
                }
                return false;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const row = document.createElement('div'); row.className = 'st-row'; row.style.gap = '1.5rem';
                const ref = document.createElement('div'); ref.className = 'st-grid';
                ref.style.gridTemplateColumns = 'repeat(5, 22px)';
                this.target.bits.forEach((b) => {
                    const d = document.createElement('div');
                    d.style.cssText = `width:22px;height:22px;border-radius:4px;background:${b ? '#f472b6' : '#191029'};border:1px solid #4c1d95;`;
                    ref.appendChild(d);
                });
                const g = document.createElement('div'); g.className = 'st-grid';
                g.style.gridTemplateColumns = 'repeat(5, 44px)';
                this.board.forEach((v, i) => {
                    const b = document.createElement('button'); b.type = 'button';
                    b.className = `st-cell${v ? ' is-on' : ''}`;
                    b.addEventListener('click', () => { beep(this.toggle(i) ? 880 : 500, 0.04); onChange(); redraw(); });
                    g.appendChild(b);
                });
                row.append(ref, g); el.appendChild(row);
            },
        };
    },
};
