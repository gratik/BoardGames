// Flag Match (#289): World flags identification desk.
const FLAGS = [
    { name: 'France', css: 'linear-gradient(90deg, #0055a4 0 33.3%, #ffffff 33.3% 66.6%, #ef4135 66.6%)', year: 1794 },
    { name: 'Japan', css: 'radial-gradient(circle at center, #bc002d 0 28%, #ffffff 28.5%)', year: 1870 },
    { name: 'Germany', css: 'linear-gradient(180deg, #000000 0 33.3%, #dd0000 33.3% 66.6%, #ffce00 66.6%)', year: 1919 },
    { name: 'Italy', css: 'linear-gradient(90deg, #009246 0 33.3%, #ffffff 33.3% 66.6%, #ce2b37 66.6%)', year: 1797 },
    { name: 'Sweden', css: 'linear-gradient(90deg, transparent 28%, #fecc00 28% 42%, transparent 42%), linear-gradient(180deg, transparent 38%, #fecc00 38% 62%, transparent 62%), #006aa7', year: 1906 },
    { name: 'Ireland', css: 'linear-gradient(90deg, #169b62 0 33.3%, #ffffff 33.3% 66.6%, #ff883e 66.6%)', year: 1848 },
    { name: 'Ukraine', css: 'linear-gradient(180deg, #0057b7 0 50%, #ffd700 50%)', year: 1918 },
    { name: 'Poland', css: 'linear-gradient(180deg, #ffffff 0 50%, #dc143c 50%)', year: 1919 },
];

export const GAME = {
    id: 'flag-match',
    name: 'Flag Match',
    like: { name: 'World Flag Atlas', year: 1794 },
    tagline: 'Identify iconic national flags and discover the year each design was first adopted!',
    games: { a: '5 Flags', b: 'All 8 Flags' },
    how: [
        'Inspect the hoisted national flag swatch carefully.',
        'Pick the matching country from the four brass choices below.',
        'Each correct answer reveals the flag’s historic adoption year!',
    ],
    controls: 'Click one of the four country buttons.',
    about: 'A pocket vexillology desk showcasing classic national banners.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const shuffled = [...FLAGS].sort(() => rng() - 0.5);
        const deck = mode === 'b' ? shuffled : shuffled.slice(0, 5);
        const makeChoices = (f) => [f.name, ...FLAGS.filter((x) => x.name !== f.name).sort(() => rng() - 0.5).slice(0, 3).map((x) => x.name)].sort(() => rng() - 0.5);
        return {
            deck, idx: 0, score: 0, over: false, choices: makeChoices(deck[0]),
            message: 'Identify the national flag shown!',
            get cur() { return this.deck[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.deck.length)}/${this.deck.length}`; },
            answer(name) {
                if (this.over) return false;
                const ok = name === this.cur.name;
                if (ok) { this.score += 150; this.message = `Correct! ${this.cur.name} (${this.cur.year})!`; }
                else this.message = `That was ${this.cur.name} (adopted ${this.cur.year}).`;
                this.idx++;
                if (this.idx >= this.deck.length) { this.over = true; this.message = `Atlas complete! Score ${this.score}`; }
                else this.choices = makeChoices(this.deck[this.idx]);
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const f = document.createElement('div'); f.className = 'at-flag';
                f.style.background = this.over ? '#c99d42' : this.cur.css;
                const g = document.createElement('div'); g.className = 'at-choices';
                if (!this.over) {
                    this.choices.forEach((n) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'at-btn'; b.textContent = n;
                        b.addEventListener('click', () => { beep(this.answer(n) ? 840 : 220, 0.05); onChange(); redraw(); });
                        g.appendChild(b);
                    });
                }
                el.append(f, g);
            },
        };
    },
};
