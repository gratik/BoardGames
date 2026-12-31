// Brandubh (#180): Traditional 7x7 Irish tafl board game.
const N = 7;
const isCorner = (r, c) => (r === 0 || r === 6) && (c === 0 || c === 6);

export const GAME = {
    id: 'brandubh',
    name: 'Brandubh',
    like: { name: 'Brandubh (Irish Tafl)', year: 1600 },
    tagline: 'Escort the Irish King from the central throne to any corner square past eight perimeter raiders.',
    games: { a: 'vs AI', b: '2P Local' },
    how: [
        'All pieces slide orthogonally like chess rooks over empty squares.',
        'Sandwich an enemy piece on two opposite sides to capture it.',
        'Defenders (♔/○) win if the King reaches any green corner; Attackers (●) win by capturing the King!',
    ],
    controls: 'Click a piece, then click a highlighted orthogonal square to move.',
    about: 'An authentic 7×7 Irish tafl variant complementing Hnefatafl.',
    create({ mode = 'a' } = {}) {
        const vsAi = mode === 'a';
        const board = Array.from({ length: N }, () => Array(N).fill(null));
        // King & 4 defenders in center cross
        board[3][3] = 'K';
        for (const [r, c] of [[2, 3], [4, 3], [3, 2], [3, 4]]) board[r][c] = 'D';
        // 8 attackers on perimeter cross
        for (const [r, c] of [[0, 3], [1, 3], [5, 3], [6, 3], [3, 0], [3, 1], [3, 5], [3, 6]]) board[r][c] = 'A';

        const state = {
            board, vsAi, turn: 'D', sel: null,
            score: 0, over: false,
            message: 'Defenders (♔/○): escort the King to any green corner!',
            get scoreLabel() { return 'Captures'; },
            get roundLabel() { return this.turn === 'D' ? 'King Side' : 'Raiders'; },
            legalFrom(r, c) {
                const p = this.board[r][c];
                if (!p) return [];
                const out = [];
                for (const [dr, dc] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
                    let nr = r + dr, nc = c + dc;
                    while (nr >= 0 && nr < N && nc >= 0 && nc < N && !this.board[nr][nc]) {
                        if (p !== 'K' && isCorner(nr, nc)) break;
                        out.push([nr, nc]);
                        nr += dr; nc += dc;
                    }
                }
                return out;
            },
            move(r1, c1, r2, c2) {
                if (this.over) return false;
                const p = this.board[r1][c1];
                if (!p) return false;
                const isDef = p === 'K' || p === 'D';
                if ((this.turn === 'D' && !isDef) || (this.turn === 'A' && isDef)) return false;
                if (!this.legalFrom(r1, c1).some(([lr, lc]) => lr === r2 && lc === c2)) return false;
                this.board[r2][c2] = p;
                this.board[r1][c1] = null;

                // Custodial captures
                for (const [dr, dc] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
                    const er = r2 + dr, ec = c2 + dc;
                    const ar = r2 + dr * 2, ac = c2 + dc * 2;
                    if (er < 0 || er >= N || ec < 0 || ec >= N) continue;
                    const enemy = this.board[er][ec];
                    if (!enemy) continue;
                    const enemyIsDef = enemy === 'K' || enemy === 'D';
                    if (enemyIsDef === isDef) continue;
                    const anvil = ar >= 0 && ar < N && ac >= 0 && ac < N ? this.board[ar][ac] : null;
                    const anvilFriendly = anvil && ((anvil === 'K' || anvil === 'D') === isDef);
                    const anvilCorner = ar >= 0 && ar < N && ac >= 0 && ac < N && isCorner(ar, ac);
                    if (anvilFriendly || anvilCorner) {
                        this.board[er][ec] = null;
                        if (enemy === 'K') {
                            this.over = true;
                            this.message = 'Raiders captured the King and WIN!';
                            return true;
                        }
                        if (this.turn === 'D') this.score += 50;
                        this.message = 'Custodial capture!';
                    }
                }
                if (p === 'K' && isCorner(r2, c2)) {
                    this.over = true;
                    this.score += 300;
                    this.message = 'The King escaped! Defenders WIN!';
                    return true;
                }
                this.turn = this.turn === 'D' ? 'A' : 'D';
                this.sel = null;
                return true;
            },
            aiMove() {
                if (!this.vsAi || this.over || this.turn !== 'A') return false;
                for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
                    if (this.board[r][c] === 'A') {
                        const ms = this.legalFrom(r, c);
                        if (ms.length) {
                            ms.sort((a, b) => (Math.abs(a[0] - 3) + Math.abs(a[1] - 3)) - (Math.abs(b[0] - 3) + Math.abs(b[1] - 3)));
                            return this.move(r, c, ms[0][0], ms[0][1]);
                        }
                    }
                }
                return false;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const grid = document.createElement('div');
                grid.className = 'br-grid';
                const opts = this.sel ? this.legalFrom(this.sel[0], this.sel[1]) : [];
                for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
                    const b = document.createElement('button');
                    b.type = 'button';
                    const p = this.board[r][c];
                    const isSel = this.sel && this.sel[0] === r && this.sel[1] === c;
                    const isOpt = opts.some(([or, oc]) => or === r && oc === c);
                    b.className = `br-cell${r === 3 && c === 3 ? ' is-throne' : ''}${isCorner(r, c) ? ' is-corner' : ''}${isSel ? ' is-sel' : ''}${isOpt ? ' is-opt' : ''}`;
                    b.textContent = p === 'K' ? '♔' : p === 'D' ? '○' : p === 'A' ? '●' : '';
                    b.style.color = p === 'A' ? '#1e1b18' : p === 'K' ? '#7c2d12' : '#1e3a8a';
                    b.addEventListener('click', () => {
                        if (this.sel && isOpt) {
                            this.move(this.sel[0], this.sel[1], r, c);
                            beep(this.over ? 880 : 520, 0.05);
                            onChange();
                            if (this.vsAi && !this.over && this.turn === 'A') {
                                setTimeout(() => { this.aiMove(); onChange(); }, 280);
                            }
                        } else if (p && ((this.turn === 'D' && p !== 'A') || (this.turn === 'A' && p === 'A'))) {
                            this.sel = [r, c];
                            onChange();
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
