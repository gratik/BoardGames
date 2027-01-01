// Speed Sums (#237): Rapid-fire phosphor mental-math terminal.
export const GAME = {
    id: 'number-sprint',
    name: 'Speed Sums',
    like: { name: 'Pocket Calculator Quiz', year: 1977 },
    tagline: 'Solve crisp mental-math equations straight on a green-phosphor calculator terminal.',
    games: { a: 'Add & Sub', b: 'Mult & Div' },
    how: [
        'Type the answer to each glowing equation and press Enter or Submit.',
        'Solve 10 problems in a row to finish with streak bonuses!',
        'Switch between Add/Sub and Mult/Div anytime.',
    ],
    controls: 'Type digits and press Enter or click Check.',
    about: 'A brisk homage to 1970s LED educational math calculators.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const hard = mode === 'b';
        const makeQ = () => {
            if (hard) {
                const a = 2 + Math.floor(rng() * 11), b = 2 + Math.floor(rng() * 9);
                return rng() < 0.5 ? { q: `${a} × ${b}`, a: a * b } : { q: `${a * b} ÷ ${b}`, a };
            }
            const a = 5 + Math.floor(rng() * 35), b = 3 + Math.floor(rng() * 25);
            return rng() < 0.5 ? { q: `${a} + ${b}`, a: a + b } : { q: `${a + b} − ${b}`, a };
        };
        return {
            cur: makeQ(), done: 0, total: 10, streak: 0, score: 0, over: false,
            message: 'Solve all 10 equations!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            submit(raw) {
                if (this.over) return false;
                const val = Number(raw);
                const ok = Number.isFinite(val) && val === this.cur.a;
                if (ok) { this.streak++; this.score += 100 + this.streak * 10; this.message = `Correct! ×${this.streak}`; }
                else { this.streak = 0; this.message = `Answer was ${this.cur.a}.`; }
                this.done++;
                if (this.done >= this.total) { this.over = true; this.message = `Done! Final score: ${this.score}`; }
                else this.cur = makeQ();
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const d = document.createElement('div'); d.className = 'ci-display'; d.textContent = this.over ? 'COMPLETE!' : `${this.cur.q} = ?`;
                const row = document.createElement('div'); row.className = 'ci-row';
                const inp = document.createElement('input'); inp.type = 'number'; inp.className = 'ci-input'; inp.disabled = this.over;
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'ci-btn primary'; btn.textContent = 'Check'; btn.disabled = this.over;
                const go = () => { if (inp.value === '') return; beep(this.submit(inp.value) ? 840 : 220, 0.05); onChange(); redraw(); };
                btn.addEventListener('click', go);
                inp.addEventListener('keydown', (e) => { if (e.key === 'Enter') go(); });
                row.append(inp, btn);
                el.append(d, row);
            },
        };
    },
};
