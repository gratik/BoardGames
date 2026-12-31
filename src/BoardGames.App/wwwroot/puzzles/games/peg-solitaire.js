// Peg Solitaire (#217): 1697 French court English-cross wooden peg board.
const VALID = (r, c) => (r >= 2 && r <= 4) || (c >= 2 && c <= 4);

export const GAME = {
    id: 'peg-solitaire',
    name: 'Peg Solitaire',
    like: { name: 'Peg Solitaire', year: 1697 },
    tagline: 'Jump golden pegs orthogonally over neighbors until only one remains in the center.',
    games: { a: 'English Cross', b: 'Quick 7-Peg' },
    how: [
        'Click a golden peg, then click an empty hole two spaces away to jump over the peg between them.',
        'The jumped peg is removed from the board.',
        'Aim to leave just 1 peg standing (classic master finish: center hole!).',
    ],
    controls: 'Click a peg, then click a valid empty hole two spaces away.',
    about: 'A carved-wood digital tribute to the classic 1697 French court board.',
    create({ mode = 'a' } = {}) {
        const board = Array.from({ length: 7 }, (_, r) =>
            Array.from({ length: 7 }, (_, c) => {
                if (!VALID(r, c)) return -1;
                if (mode === 'b') {
                    return (Math.abs(r - 3) + Math.abs(c - 3) <= 2 && !(r === 3 && c === 3)) ? 1 : 0;
                }
                return r === 3 && c === 3 ? 0 : 1;
            }));
        return {
            board, sel: null, moves: 0, score: 0, over: false,
            message: 'Jump adjacent pegs — leave just 1 peg standing!',
            count() {
                let n = 0;
                for (const row of this.board) for (const x of row) if (x === 1) n++;
                return n;
            },
            get scoreLabel() { return 'Pegs'; },
            get roundLabel() { return `Moves ${this.moves}`; },
            hasAnyMove() {
                for (let r = 0; r < 7; r++) for (let c = 0; c < 7; c++) {
                    if (this.board[r][c] !== 1) continue;
                    for (const [dr, dc] of [[2, 0], [-2, 0], [0, 2], [0, -2]]) {
                        const nr = r + dr, nc = c + dc;
                        if (nr >= 0 && nr < 7 && nc >= 0 && nc < 7 && this.board[nr][nc] === 0 && this.board[r + dr / 2][c + dc / 2] === 1) return true;
                    }
                }
                return false;
            },
            jump(r1, c1, r2, c2) {
                if (this.over || this.board[r1]?.[c1] !== 1 || this.board[r2]?.[c2] !== 0) return false;
                if (!((Math.abs(r1 - r2) === 2 && c1 === c2) || (Math.abs(c1 - c2) === 2 && r1 === r2))) return false;
                const mr = (r1 + r2) / 2, mc = (c1 + c2) / 2;
                if (this.board[mr][mc] !== 1) return false;
                this.board[r1][c1] = 0; this.board[mr][mc] = 0; this.board[r2][c2] = 1;
                this.moves++; this.sel = null;
                this.score = this.moves * 25;
                if (!this.hasAnyMove()) {
                    const left = this.count();
                    this.over = true;
                    this.message = left === 1 ? 'PERFECT! Only 1 peg left!' : `No more jumps — ${left} pegs left.`;
                }
                return true;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const grid = document.createElement('div');
                grid.className = 'ps-grid';
                for (let r = 0; r < 7; r++) for (let c = 0; c < 7; c++) {
                    const v = this.board[r][c];
                    const b = document.createElement('button');
                    b.type = 'button';
                    b.className = `ps-cell${v === -1 ? ' is-void' : v === 0 ? ' is-empty' : ''}${this.sel && this.sel[0] === r && this.sel[1] === c ? ' is-sel' : ''}`;
                    b.textContent = v === 1 ? '●' : '';
                    b.addEventListener('click', () => {
                        if (this.sel && v === 0) {
                            if (this.jump(this.sel[0], this.sel[1], r, c)) beep(this.over ? 880 : 540, 0.05);
                            onChange();
                        } else if (v === 1) {
                            this.sel = [r, c]; onChange();
                        }
                    });
                    grid.appendChild(b);
                }
                el.appendChild(grid);
            },
        };
    },
};
