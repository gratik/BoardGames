// Signal Flags (#260): International Code of Signals maritime flag quiz.
const FLAGS = [
    { letter: 'A', name: 'Alfa', css: 'linear-gradient(90deg, #f8fafc 50%, #1d4ed8 50%)', meaning: 'Diver down' },
    { letter: 'B', name: 'Bravo', css: '#dc2626', meaning: 'Dangerous cargo' },
    { letter: 'C', name: 'Charlie', css: 'linear-gradient(180deg, #1d4ed8 0 20%, #f8fafc 20% 40%, #dc2626 40% 60%, #f8fafc 60% 80%, #1d4ed8 80%)', meaning: 'Affirmative' },
    { letter: 'D', name: 'Delta', css: 'linear-gradient(180deg, #facc15 0 25%, #1d4ed8 25% 75%, #facc15 75%)', meaning: 'Keep clear' },
    { letter: 'H', name: 'Hotel', css: 'linear-gradient(90deg, #f8fafc 50%, #dc2626 50%)', meaning: 'Pilot on board' },
    { letter: 'J', name: 'Juliett', css: 'linear-gradient(180deg, #1d4ed8 0 33%, #f8fafc 33% 66%, #1d4ed8 66%)', meaning: 'Keep well clear' },
    { letter: 'O', name: 'Oscar', css: 'linear-gradient(135deg, #dc2626 50%, #facc15 50%)', meaning: 'Man overboard' },
    { letter: 'P', name: 'Papa', css: 'radial-gradient(square at center, #f8fafc 35%, #1d4ed8 35%)', meaning: 'In harbour / Blue Peter' },
    { letter: 'S', name: 'Sierra', css: 'radial-gradient(circle, #1d4ed8 35%, #f8fafc 35%)', meaning: 'Astern propulsion' },
    { letter: 'U', name: 'Uniform', css: 'conic-gradient(#dc2626 0 25%, #f8fafc 25% 50%, #dc2626 50% 75%, #f8fafc 75%)', meaning: 'Standing into danger' },
];

export const GAME = {
    id: 'signal-flags',
    name: 'Signal Flags',
    like: { name: 'International Code of Signals', year: 1857 },
    tagline: 'Identify historic maritime ICS signal pennants hoisted across the ship’s yardarm!',
    games: { a: 'Flag Names', b: 'Meanings' },
    how: [
        'Inspect the hoisted maritime signal flag pattern carefully.',
        'Pick the matching NATO/ICS flag name (or maritime meaning in Mode B).',
        'Score clean streaks across all eight hoisted signals!',
    ],
    controls: 'Click one of the four signal answer buttons below the flag.',
    about: 'Based on the 1857 International Code of Signals adopted by fleets worldwide.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const deck = [...FLAGS].sort(() => rng() - 0.5).slice(0, 8);
        const makeChoices = (f) => {
            const label = (x) => mode === 'b' ? x.meaning : `${x.letter} · ${x.name}`;
            const others = FLAGS.filter((x) => x.letter !== f.letter).sort(() => rng() - 0.5).slice(0, 3);
            return [label(f), ...others.map(label)].sort(() => rng() - 0.5);
        };
        return {
            deck, idx: 0, score: 0, over: false,
            choices: makeChoices(deck[0]),
            message: mode === 'b' ? 'What does this hoisted flag mean?' : 'Identify this maritime signal flag!',
            get cur() { return this.deck[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.deck.length)}/${this.deck.length}`; },
            answer(choice) {
                if (this.over) return false;
                const expected = mode === 'b' ? this.cur.meaning : `${this.cur.letter} · ${this.cur.name}`;
                const ok = choice === expected;
                if (ok) { this.score += 125; this.message = `Correct! ${this.cur.name} — ${this.cur.meaning}.`; }
                else this.message = `That was ${this.cur.letter} · ${this.cur.name}.`;
                this.idx++;
                if (this.idx >= this.deck.length) { this.over = true; this.message = `Watch complete! Score ${this.score}`; }
                else this.choices = makeChoices(this.deck[this.idx]);
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.style.cssText = 'display:grid;place-items:center;gap:0.85rem;width:100%;';
                const box = document.createElement('div'); box.className = 'nv-flag-box';
                const f = document.createElement('div'); f.className = 'nv-flag';
                if (!this.over) {
                    const bg = this.cur.letter === 'P'
                        ? 'repeating-linear-gradient(0deg, #1d4ed8 0 18px, #1d4ed8 18px)' : this.cur.css;
                    f.style.background = bg;
                    if (this.cur.letter === 'P') {
                        f.innerHTML = '<div style="width:42px;height:28px;margin:16px auto;background:#f8fafc;"></div>';
                    }
                } else {
                    f.style.background = '#d4a64a';
                    f.innerHTML = '<div style="display:grid;place-items:center;height:100%;color:#161108;font-weight:900;">DONE</div>';
                }
                box.appendChild(f);
                const grid = document.createElement('div'); grid.className = 'nv-choices';
                if (!this.over) {
                    this.choices.forEach((c) => {
                        const b = document.createElement('button');
                        b.type = 'button'; b.className = 'nv-btn'; b.textContent = c;
                        b.addEventListener('click', () => { beep(this.answer(c) ? 840 : 240, 0.05); onChange(); redraw(); });
                        grid.appendChild(b);
                    });
                }
                wrap.append(box, grid); el.appendChild(wrap);
            },
        };
    },
};
