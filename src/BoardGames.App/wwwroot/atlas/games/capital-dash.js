// Capital Dash (#290): World capitals geography trainer.
const CAPS = [
    { c: 'Japan', cap: 'Tokyo' },
    { c: 'Egypt', cap: 'Cairo' },
    { c: 'Brazil', cap: 'Brasília' },
    { c: 'Canada', cap: 'Ottawa' },
    { c: 'Australia', cap: 'Canberra' },
    { c: 'Spain', cap: 'Madrid' },
    { c: 'Norway', cap: 'Oslo' },
    { c: 'Kenya', cap: 'Nairobi' },
];

export const GAME = {
    id: 'capital-dash',
    name: 'Capital Dash',
    like: { name: 'World Gazetteer', year: 1855 },
    tagline: 'Name the true capital city of iconic nations across all six inhabited continents!',
    games: { a: '5 Countries', b: 'All 8 Countries' },
    how: ['Read the featured country name.', 'Pick its official capital city from the four choices.', 'Finish cleanly for max Atlas points!'],
    controls: 'Click the correct capital city button.',
    about: 'A quick pocket gazetteer celebrating world capitals.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const shuffled = [...CAPS].sort(() => rng() - 0.5);
        const deck = mode === 'b' ? shuffled : shuffled.slice(0, 5);
        const makeChoices = (x) => [x.cap, ...CAPS.filter((y) => y.cap !== x.cap).sort(() => rng() - 0.5).slice(0, 3).map((y) => y.cap)].sort(() => rng() - 0.5);
        return {
            deck, idx: 0, score: 0, over: false, choices: makeChoices(deck[0]),
            message: 'Select the capital city!',
            get cur() { return this.deck[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.deck.length)}/${this.deck.length}`; },
            answer(cap) {
                if (this.over) return false;
                const ok = cap === this.cur.cap;
                if (ok) { this.score += 150; this.message = `Correct! ${this.cur.cap}, ${this.cur.c}!`; }
                else this.message = `Capital of ${this.cur.c} is ${this.cur.cap}.`;
                this.idx++;
                if (this.idx >= this.deck.length) { this.over = true; this.message = `Finished! Score ${this.score}`; }
                else this.choices = makeChoices(this.deck[this.idx]);
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'at-prompt';
                p.textContent = this.over ? 'ROUTE COMPLETE' : `Capital of ${this.cur.c}?`;
                const g = document.createElement('div'); g.className = 'at-choices';
                if (!this.over) {
                    this.choices.forEach((cap) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'at-btn'; b.textContent = cap;
                        b.addEventListener('click', () => { beep(this.answer(cap) ? 840 : 220, 0.05); onChange(); redraw(); });
                        g.appendChild(b);
                    });
                }
                el.append(p, g);
            },
        };
    },
};
