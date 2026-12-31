// Creek Crossing (#168): Original roll-and-write dice-drafting bridge sketch game.
const W = 6, H = 5;

export const GAME = {
    id: 'creek-crossing',
    name: 'Creek Crossing',
    like: { name: 'Creek Crossing', year: 2026 },
    tagline: 'Roll wooden dice each round to sketch bridge planks and stepping stones across the creek.',
    games: { a: '10 Rolls', b: '12 Rolls' },
    how: [
        'Each roll gives you 3 wooden dice. Click a die to select its column (1–6).',
        'Click any empty square in that matching column to sketch a wooden bridge plank (+15) or river stepping stone (+25).',
        'Complete a full top-to-bottom column crossing across both banks and the blue creek for a +120 span bonus!',
    ],
    controls: 'Pick a die (1–6), then click an open square in that numbered column.',
    about: 'An original Board Games OS roll-and-write sheet built for quick desk sessions.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const maxRolls = mode === 'b' ? 12 : 10;
        const board = Array.from({ length: H }, (_, r) => Array.from({ length: W }, () => (r >= 1 && r <= 3 ? 'creek' : 'bank')));
        const roll3 = () => [1 + Math.floor(rng() * 6), 1 + Math.floor(rng() * 6), 1 + Math.floor(rng() * 6)];

        const state = {
            rollsLeft: maxRolls,
            dice: roll3(),
            selected: 0,
            board,
            score: 0,
            spanBonus: false,
            over: false,
            message: 'Select a die, then click a square in that column!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Rolls ${this.rollsLeft}`; },
            place(r, c) {
                if (this.over || this.selected < 0) return false;
                if (this.dice[this.selected] !== c + 1) {
                    this.message = `Die ${this.dice[this.selected]} must go in column ${this.dice[this.selected]}!`;
                    return false;
                }
                const cell = this.board[r][c];
                if (cell === 'bridge' || cell === 'stone') return false;
                if (cell === 'creek') {
                    this.board[r][c] = 'bridge';
                    this.score += 25;
                    this.message = 'Bridge plank laid! +25';
                } else {
                    this.board[r][c] = 'stone';
                    this.score += 15;
                    this.message = 'Stepping stone sketched! +15';
                }
                // Check continuous vertical crossing bonus (any column connected rows 0..4)
                if (!this.spanBonus) {
                    for (let col = 0; col < W; col++) {
                        if (this.board.every((row) => row[col] === 'bridge' || row[col] === 'stone')) {
                            this.spanBonus = true;
                            this.score += 120;
                            this.message = `Full crossing at column ${col + 1}! +120 bonus!`;
                            break;
                        }
                    }
                }
                this.rollsLeft--;
                if (this.rollsLeft <= 0) {
                    this.over = true;
                    this.message = `Sheet complete — Final score: ${this.score}!`;
                } else {
                    this.dice = roll3();
                    this.selected = 0;
                }
                return true;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'cc-wrap';

                const diceRow = document.createElement('div');
                diceRow.className = 'cc-dice';
                this.dice.forEach((val, idx) => {
                    const b = document.createElement('button');
                    b.type = 'button';
                    b.className = `cc-die${this.selected === idx ? ' is-sel' : ''}`;
                    b.textContent = String(val);
                    b.disabled = this.over;
                    b.addEventListener('click', () => { this.selected = idx; beep(420, 0.03); onChange(); });
                    diceRow.appendChild(b);
                });
                wrap.appendChild(diceRow);

                const grid = document.createElement('div');
                grid.className = 'cc-grid';
                for (let c = 0; c < W; c++) {
                    const hdr = document.createElement('div');
                    hdr.style.cssText = 'text-align:center;font:800 0.78rem ui-monospace,monospace;color:#1e3252;';
                    hdr.textContent = `Col ${c + 1}`;
                    grid.appendChild(hdr);
                }
                for (let r = 0; r < H; r++) for (let c = 0; c < W; c++) {
                    const cell = this.board[r][c];
                    const btn = document.createElement('button');
                    btn.type = 'button';
                    btn.className = `cc-cell is-${cell}`;
                    btn.textContent = cell === 'bridge' ? '══' : cell === 'stone' ? '●' : cell === 'creek' ? '≈' : '·';
                    btn.addEventListener('click', () => {
                        if (this.place(r, c)) {
                            beep(this.over ? 880 : 620, 0.05);
                            onChange();
                        } else {
                            beep(200, 0.04);
                            onChange();
                        }
                    });
                    grid.appendChild(btn);
                }
                wrap.appendChild(grid);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
