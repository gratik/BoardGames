// Interval Ear (#297): Identify musical intervals by ear via Web Audio synthesis.
const INTERVALS = [
    { name: 'Minor 3rd', semi: 3 },
    { name: 'Major 3rd', semi: 4 },
    { name: 'Perfect 4th', semi: 5 },
    { name: 'Perfect 5th', semi: 7 },
    { name: 'Major 6th', semi: 9 },
    { name: 'Octave', semi: 12 },
];
const freqOf = (semi) => 261.63 * Math.pow(2, semi / 12);

export const GAME = {
    id: 'interval-ear',
    name: 'Interval Ear',
    like: { name: 'Solfege & Ear Training', year: 1025 },
    tagline: 'Listen closely to two synthesized tones from C4 and identify the exact musical interval!',
    games: { a: '5 Rounds', b: 'Full Drill' },
    how: ['Click ▶ Play Interval to hear both notes in sequence.', 'Pick the matching interval name from the four choices.', 'Train your ear across thirds, fourths, fifths, sixths, and octaves!'],
    controls: 'Click ▶ Play Interval · choose the interval button below.',
    about: 'Rooted in Guido d’Arezzo’s eleventh-century solmization ear-training method.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const total = mode === 'b' ? 8 : 5;
        const roll = () => {
            const target = INTERVALS[Math.floor(rng() * INTERVALS.length)];
            const choices = [target.name, ...INTERVALS.filter((x) => x.name !== target.name).sort(() => rng() - 0.5).slice(0, 3).map((x) => x.name)].sort(() => rng() - 0.5);
            return { target, choices };
        };
        return {
            cur: roll(), done: 0, total, score: 0, over: false,
            message: 'Press Play Interval and listen closely!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            answer(name) {
                if (this.over) return false;
                const ok = name === this.cur.target.name;
                if (ok) { this.score += 150; this.message = `Correct! ${this.cur.target.name}!`; }
                else this.message = `That was a ${this.cur.target.name}.`;
                this.done++;
                if (this.done >= this.total) { this.over = true; this.message = `Ear drill complete! Score ${this.score}`; }
                else this.cur = roll();
                return ok;
            },
            mount(el, { onChange, redraw, playFreq }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'th-prompt';
                p.textContent = this.over ? 'ETUDE COMPLETE' : `Interval #${this.done + 1} · C4 → ?`;
                const hear = document.createElement('button'); hear.type = 'button'; hear.className = 'th-btn primary';
                hear.textContent = '▶ Play Interval'; hear.disabled = this.over;
                hear.addEventListener('click', () => { playFreq(freqOf(0), 0, 0.34); playFreq(freqOf(this.cur.target.semi), 0.38, 0.42); });
                const g = document.createElement('div'); g.className = 'th-choices';
                if (!this.over) {
                    this.cur.choices.forEach((n) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'th-btn'; b.textContent = n;
                        b.addEventListener('click', () => { const ok = this.answer(n); playFreq(ok ? 659.25 : 220, 0, 0.16); onChange(); redraw(); });
                        g.appendChild(b);
                    });
                }
                el.append(p, hear, g);
            },
        };
    },
};
