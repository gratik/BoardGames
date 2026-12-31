// Block Drop (#222): 1984-style falling tetromino stacker on an amber/green phosphor grid.
const COLS = 10, ROWS = 16;
const SHAPES = [
    [[1, 1, 1, 1]],
    [[1, 1], [1, 1]],
    [[0, 1, 0], [1, 1, 1]],
    [[1, 0, 0], [1, 1, 1]],
    [[0, 0, 1], [1, 1, 1]],
    [[1, 1, 0], [0, 1, 1]],
];
const COLS_HEX = ['#38bdf8', '#facc15', '#c084fc', '#fb923c', '#60a5fa', '#4ade80'];

function rot(m) {
    return m[0].map((_, i) => m.map((row) => row[i]).reverse());
}

export const GAME = {
    id: 'block-drop',
    name: 'Block Drop',
    like: { name: 'Tetris-style Stacker', year: 1984 },
    tagline: 'Rotate and slot falling phosphor blocks to clear solid horizontal rows.',
    games: { a: 'Standard', b: 'Fast Drop' },
    how: [
        'Use ← / → to shift pieces, ↑ or ACT to rotate, and ↓ to drop faster.',
        'Fill a full row of 10 blocks to clear it for +100 points!',
        'Stop the stack from reaching the top CRT edge.',
    ],
    controls: '← / → move · ↑ / ACT rotate · ↓ soft drop.',
    about: 'An original phosphor tribute to classic 1984 falling-block stackers.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const dropEvery = mode === 'b' ? 0.30 : 0.48;
        const board = Array.from({ length: ROWS }, () => Array(COLS).fill(null));
        const nextPiece = () => {
            const idx = Math.floor(rng() * SHAPES.length);
            return { s: SHAPES[idx], c: COLS_HEX[idx], x: 3, y: 0 };
        };
        const state = {
            board, cur: nextPiece(), acc: 0, lines: 0, score: 0, over: false, sounds: [],
            message: 'Stack rows cleanly across the phosphor well!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Lines ${this.lines}`; },
            fits(s, x, y) {
                return s.every((row, r) => row.every((v, c) => !v || (x + c >= 0 && x + c < COLS && y + r < ROWS && (y + r < 0 || !this.board[y + r][x + c]))));
            },
            lock() {
                this.cur.s.forEach((row, r) => row.forEach((v, c) => {
                    if (v && this.cur.y + r >= 0) this.board[this.cur.y + r][this.cur.x + c] = this.cur.c;
                }));
                let cleared = 0;
                for (let r = ROWS - 1; r >= 0; r--) {
                    if (this.board[r].every(Boolean)) {
                        this.board.splice(r, 1);
                        this.board.unshift(Array(COLS).fill(null));
                        cleared++; r++;
                    }
                }
                if (cleared) { this.lines += cleared; this.score += cleared * 100; this.sounds.push('score'); }
                else this.sounds.push('hit');
                this.cur = nextPiece();
                if (!this.fits(this.cur.s, this.cur.x, this.cur.y)) {
                    this.over = true; this.message = `Topped out! Lines: ${this.lines} · Score ${this.score}`; this.sounds.push('miss');
                }
            },
            hold(d, down) {
                if (!down || this.over) return;
                if (d === 'left' && this.fits(this.cur.s, this.cur.x - 1, this.cur.y)) this.cur.x--;
                if (d === 'right' && this.fits(this.cur.s, this.cur.x + 1, this.cur.y)) this.cur.x++;
                if (d === 'down') {
                    if (this.fits(this.cur.s, this.cur.x, this.cur.y + 1)) this.cur.y++;
                    else this.lock();
                }
                if (d === 'up' || d === 'act') {
                    const r = rot(this.cur.s);
                    if (this.fits(r, this.cur.x, this.cur.y)) this.cur.s = r;
                }
            },
            tick(dt) {
                if (this.over) return;
                this.acc += dt;
                if (this.acc >= dropEvery) {
                    this.acc -= dropEvery;
                    if (this.fits(this.cur.s, this.cur.x, this.cur.y + 1)) this.cur.y++;
                    else this.lock();
                }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#0b140d'; ctx.fillRect(0, 0, w, h);
                const cell = 22, ox = (w - COLS * cell) / 2, oy = 14;
                ctx.strokeStyle = '#2e4c36'; ctx.lineWidth = 2; ctx.strokeRect(ox - 2, oy - 2, COLS * cell + 4, ROWS * cell + 4);
                for (let r = 0; r < ROWS; r++) for (let c = 0; c < COLS; c++) {
                    if (this.board[r][c]) {
                        ctx.fillStyle = this.board[r][c];
                        ctx.fillRect(ox + c * cell + 1, oy + r * cell + 1, cell - 2, cell - 2);
                    }
                }
                ctx.fillStyle = this.cur.c;
                this.cur.s.forEach((row, r) => row.forEach((v, c) => {
                    if (v) ctx.fillRect(ox + (this.cur.x + c) * cell + 1, oy + (this.cur.y + r) * cell + 1, cell - 2, cell - 2);
                }));
            },
        };
        return state;
    },
};
