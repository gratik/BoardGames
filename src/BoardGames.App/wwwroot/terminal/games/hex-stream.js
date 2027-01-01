// Hex Stream (#268): Match 2-digit hexadecimal nibbles along a punch-card memory tape.
export const GAME = {
    id: 'hex-stream',
    name: 'Hex Stream',
    like: { name: 'Hex Monitor Tape', year: 1976 },
    tagline: 'Decode the decimal value of glowing 2-digit hexadecimal bytes off the amber monitor tape!',
    games: { a: 'Small Bytes', b: 'Full Bytes' },
    how: [
        'Each round prints a hexadecimal byte such as 0x1A or 0xFF on the punch tape.',
        'Pick its exact decimal integer value from the four buttons below.',
        'Clear all 6 memory bytes without missing a nibble!',
    ],
    controls: 'Click the decimal value matching the displayed hex byte.',
    about: 'A pocket tribute to 1970s machine-code hex monitor ROM displays.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const cap = mode === 'b' ? 255 : 47;
        const roll = () => 10 + Math.floor(rng() * (cap - 9));
        const makeQ = () => {
            const val = roll();
            const set = new Set([val]);
            while (set.size < 4) set.add(Math.max(1, val + Math.floor((rng() - 0.5) * 20)));
            return { val, hex: `0x${val.toString(16).toUpperCase().padStart(2, '0')}`, choices: [...set].sort((a, b) => a - b) };
        };
        return {
            cur: makeQ(), done: 0, total: 6, score: 0, over: false,
            message: 'Select the decimal match for the hex byte!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            answer(n) {
                if (this.over) return false;
                const ok = Number(n) === this.cur.val;
                if (ok) { this.score += 150; this.message = `CORRECT! ${this.cur.hex} = ${this.cur.val}`; }
                else this.message = `${this.cur.hex} was ${this.cur.val}.`;
                this.done++;
                if (this.done >= this.total) { this.over = true; this.message = `Tape decoded! Score ${this.score}`; }
                else this.cur = makeQ();
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const scr = document.createElement('div'); scr.className = 'tm-screen';
                scr.style.fontSize = '1.8rem';
                scr.textContent = this.over ? '0xDONE' : this.cur.hex;
                const grid = document.createElement('div'); grid.className = 'tm-choices';
                if (!this.over) {
                    this.cur.choices.forEach((n) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'tm-btn';
                        b.textContent = String(n);
                        b.addEventListener('click', () => { beep(this.answer(n) ? 840 : 210, 0.05); onChange(); redraw(); });
                        grid.appendChild(b);
                    });
                }
                el.append(scr, grid);
            },
        };
    },
};
