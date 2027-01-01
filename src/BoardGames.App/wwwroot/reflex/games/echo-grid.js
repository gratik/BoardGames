// Echo Grid (#233): Progressive flashing spatial memory matrix.
export const GAME = {
    id: 'echo-grid',
    name: 'Pattern Recall',
    like: { name: 'Memory Matrix', year: 1990 },
    tagline: 'Memorize the glowing cyan tiles before they fade, then tap every single one back!',
    games: { a: '4×4 Grid', b: '5×5 Grid' },
    how: [
        'Each round flashes a random pattern of cyan squares briefly.',
        'Once they fade dark, click/tap every square that lit up!',
        'Clear all target squares to level up with an extra tile.',
    ],
    controls: 'Click Show Pattern, memorize, then tap matching dark tiles.',
    about: 'A clean phosphor spatial-memory trainer inspired by classic desk tests.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const n = mode === 'b' ? 5 : 4;
        const makeTarget = (count) => {
            const set = new Set();
            while (set.size < Math.min(count, n * n - 1)) set.add(Math.floor(rng() * n * n));
            return set;
        };
        const state = {
            n, level: 1, showing: true,
            target: makeTarget(3),
            picked: new Set(),
            wrong: new Set(),
            score: 0, over: false,
            message: 'Memorize the glowing cyan tiles, then tap them!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Lv ${this.level}`; },
            tap(idx) {
                if (this.over || this.picked.has(idx)) return false;
                this.showing = false;
                if (this.target.has(idx)) {
                    this.picked.add(idx);
                    this.score += 30;
                    if (this.picked.size === this.target.size) {
                        this.level++;
                        this.score += 100;
                        this.target = makeTarget(2 + this.level);
                        this.picked = new Set();
                        this.wrong = new Set();
                        this.showing = true;
                        this.message = `Cleared! Level ${this.level} — memorize!`;
                    }
                    return true;
                }
                this.wrong.add(idx);
                this.over = true;
                this.message = `Missed! Reached level ${this.level} (Score ${this.score}).`;
                return false;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.style.cssText = 'display:grid;gap:0.75rem;place-items:center;';
                const grid = document.createElement('div');
                grid.className = 'eg-grid';
                grid.style.gridTemplateColumns = `repeat(${this.n}, 54px)`;
                for (let i = 0; i < this.n * this.n; i++) {
                    const b = document.createElement('button');
                    b.type = 'button';
                    const cls = this.showing && this.target.has(i) ? ' is-flash'
                        : this.picked.has(i) ? ' is-ok'
                        : this.wrong.has(i) ? ' is-bad' : '';
                    b.className = `eg-cell${cls}`;
                    b.addEventListener('click', () => {
                        const ok = this.tap(i);
                        beep(ok ? 720 : 220, 0.05);
                        onChange(); redraw();
                    });
                    grid.appendChild(b);
                }
                const hideBtn = document.createElement('button');
                hideBtn.type = 'button'; hideBtn.className = 'rx-btn';
                hideBtn.textContent = this.showing ? 'Hide & Recall' : 'Peek Again';
                hideBtn.addEventListener('click', () => { this.showing = !this.showing; redraw(); });
                wrap.append(grid, hideBtn);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
