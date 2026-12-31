// Tower of Hanoi (#218): Classic 3-peg lacquered disc tower puzzle.
const COLORS = ['#ef4444', '#f59e0b', '#10b981', '#3b82f6', '#8b5cf6'];

export const GAME = {
    id: 'tower-of-hanoi',
    name: 'Tower of Hanoi',
    like: { name: 'Tower of Hanoi', year: 1883 },
    tagline: 'Transfer the entire stack of lacquered discs to the right peg without placing large on small.',
    games: { a: '4 Discs (Par 15)', b: '5 Discs (Par 31)' },
    how: [
        'Click any peg to pick up its top disc, then click a destination peg to place it.',
        'You can never place a wider disc on top of a narrower disc.',
        'Move the full stack onto the right-hand peg to win!',
    ],
    controls: 'Click source peg, then click destination peg.',
    about: 'An original digital tribute to Édouard Lucas’s 1883 mathematical legend.',
    create({ mode = 'a' } = {}) {
        const count = mode === 'b' ? 5 : 4;
        const pegs = [Array.from({ length: count }, (_, i) => count - i), [], []];
        return {
            count, pegs, sel: -1, moves: 0, score: 0, over: false,
            message: `Move all ${count} discs to the right peg!`,
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Moves ${this.moves}`; },
            move(from, to) {
                if (this.over || from === to || !this.pegs[from]?.length) return false;
                const d = this.pegs[from][this.pegs[from].length - 1];
                const topTo = this.pegs[to][this.pegs[to].length - 1];
                if (topTo !== undefined && topTo < d) {
                    this.message = 'Can’t place a larger disc on a smaller one!';
                    return false;
                }
                this.pegs[from].pop();
                this.pegs[to].push(d);
                this.moves++;
                if (this.pegs[2].length === this.count) {
                    this.over = true;
                    const par = (1 << this.count) - 1;
                    this.score = Math.max(100, 400 - (this.moves - par) * 15);
                    this.message = `Tower moved in ${this.moves} moves (Par ${par})! +${this.score}`;
                }
                return true;
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'th-wrap';
                this.pegs.forEach((stack, i) => {
                    const p = document.createElement('div');
                    p.className = `th-peg${this.sel === i ? ' is-sel' : ''}`;
                    stack.forEach((size) => {
                        const d = document.createElement('div');
                        d.className = 'th-disc';
                        d.style.width = `${30 + size * 18}px`;
                        d.style.background = COLORS[(size - 1) % COLORS.length];
                        p.appendChild(d);
                    });
                    p.addEventListener('click', () => {
                        if (this.sel < 0) {
                            if (stack.length) this.sel = i;
                        } else if (this.sel === i) {
                            this.sel = -1;
                        } else {
                            if (this.move(this.sel, i)) beep(this.over ? 880 : 540, 0.05);
                            this.sel = -1;
                        }
                        onChange();
                    });
                    wrap.appendChild(p);
                });
                el.appendChild(wrap);
            },
        };
    },
};
