// Slide Ring (#183): Original marble-pushing abstract — eject 4 rival marbles off the rim!
const N = 5;

export const GAME = {
    id: 'slide-ring',
    name: 'Slide Ring',
    like: { name: 'Abalone / Push Abstract', year: 1987 },
    tagline: 'Slide rows of marbles one step across the carved ring to shove your rival off the edge!',
    games: { a: 'vs AI', b: '2P Local' },
    how: [
        'Click one of your blue marbles (●), then click an adjacent square to shove the whole line 1 step.',
        'Push red rival marbles (▲) off the 5×5 rim to score ejections!',
        'First player to eject 4 rival marbles wins the ring.',
    ],
    controls: 'Click a marble, then click any adjacent square to push along that line.',
    about: 'An original carved-wood marble-pushing abstract.',
    create({ mode = 'a' } = {}) {
        const vsAi = mode === 'a';
        const board = Array.from({ length: N }, (_, r) =>
            Array.from({ length: N }, (_, c) => (r === 0 ? 2 : r === 4 ? 1 : r === 1 && c >= 1 && c <= 3 ? 2 : r === 3 && c >= 1 && c <= 3 ? 1 : 0)));

        const state = {
            board, vsAi, turn: 1, sel: null,
            ejected: [0, 0], over: false,
            message: 'Blue ●: select a marble and click an adjacent square to shove!',
            get score() { return this.ejected[0] * 100; },
            get scoreLabel() { return 'Ejected'; },
            get roundLabel() { return `B:${this.ejected[0]} R:${this.ejected[1]}`; },
            push(r, c, dr, dc) {
                if (this.over || this.board[r]?.[c] !== this.turn) return false;
                if (Math.abs(dr) + Math.abs(dc) !== 1) return false;
                const chain = [];
                let cr = r, cc = c;
                while (cr >= 0 && cr < N && cc >= 0 && cc < N && this.board[cr][cc] !== 0) {
                    chain.push([cr, cc, this.board[cr][cc]]);
                    cr += dr; cc += dc;
                }
                const outOfBounds = cr < 0 || cr >= N || cc < 0 || cc >= N;
                if (outOfBounds) {
                    const popped = chain[chain.length - 1][2];
                    if (popped === this.turn) {
                        this.message = 'Can’t shove your own marble off the edge!';
                        return false;
                    }
                    this.ejected[this.turn - 1]++;
                    this.message = `Ejected a marble! (${this.ejected[0]}–${this.ejected[1]})`;
                } else {
                    this.board[cr][cc] = chain[chain.length - 1][2];
                }
                for (let i = chain.length - 1; i > 0; i--) {
                    this.board[chain[i][0]][chain[i][1]] = chain[i - 1][2];
                }
                this.board[r][c] = 0;
                if (this.ejected[0] >= 4 || this.ejected[1] >= 4) {
                    this.over = true;
                    this.message = this.ejected[0] >= 4 ? 'Blue ejected 4 marbles and WINS!' : 'Red ejected 4 marbles and WINS!';
                } else {
                    this.turn = this.turn === 1 ? 2 : 1;
                }
                this.sel = null;
                return true;
            },
            aiMove() {
                if (!this.vsAi || this.over || this.turn !== 2) return false;
                for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
                    if (this.board[r][c] === 2) {
                        for (const [dr, dc] of [[1, 0], [0, 1], [0, -1], [-1, 0]]) {
                            if (this.push(r, c, dr, dc)) return true;
                        }
                    }
                }
                return false;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const grid = document.createElement('div');
                grid.className = 'sr-grid';
                for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
                    const b = document.createElement('button');
                    b.type = 'button';
                    const v = this.board[r][c];
                    const isSel = this.sel && this.sel[0] === r && this.sel[1] === c;
                    b.className = `sr-cell${v === 1 ? ' is-p1' : v === 2 ? ' is-p2' : ''}${isSel ? ' is-sel' : ''}`;
                    b.textContent = v === 1 ? '●' : v === 2 ? '▲' : '';
                    b.addEventListener('click', () => {
                        if (this.sel && Math.abs(r - this.sel[0]) + Math.abs(c - this.sel[1]) === 1) {
                            if (this.push(this.sel[0], this.sel[1], r - this.sel[0], c - this.sel[1])) {
                                beep(this.over ? 880 : 540, 0.05);
                                onChange();
                                if (this.vsAi && !this.over && this.turn === 2) {
                                    setTimeout(() => { this.aiMove(); onChange(); }, 300);
                                }
                            } else onChange();
                        } else if (v === this.turn) {
                            this.sel = [r, c]; onChange();
                        }
                    });
                    grid.appendChild(b);
                }
                el.appendChild(grid);
            },
        };
        return state;
    },
};
