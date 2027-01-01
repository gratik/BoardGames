// Time Zones (#291): Match iconic cities to their standard UTC time offset.
const ZONES = [
    { city: 'London', utc: 'UTC+0' },
    { city: 'New York', utc: 'UTC−5' },
    { city: 'Paris', utc: 'UTC+1' },
    { city: 'Tokyo', utc: 'UTC+9' },
    { city: 'Sydney', utc: 'UTC+10' },
    { city: 'Los Angeles', utc: 'UTC−8' },
];

export const GAME = {
    id: 'time-zones',
    name: 'Time Zones',
    like: { name: 'Prime Meridian Conference', year: 1884 },
    tagline: 'Match major world cities around Greenwich to their standard UTC meridian offset!',
    games: { a: '4 Cities', b: 'All 6 Cities' },
    how: ['Remember: London sits on the 1884 Greenwich Prime Meridian (UTC+0).', 'East of Greenwich adds hours (+1 to +12); West subtracts (−1 to −12).', 'Pick the exact standard UTC offset for each city!'],
    controls: 'Click the matching UTC offset chip.',
    about: 'Honoring the 1884 International Meridian Conference that unified world clocks.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const shuffled = [...ZONES].sort(() => rng() - 0.5);
        const deck = mode === 'b' ? shuffled : shuffled.slice(0, 4);
        const makeChoices = (z) => [z.utc, ...ZONES.filter((x) => x.utc !== z.utc).sort(() => rng() - 0.5).slice(0, 3).map((x) => x.utc)].sort(() => rng() - 0.5);
        return {
            deck, idx: 0, score: 0, over: false, choices: makeChoices(deck[0]),
            message: 'Select the city’s standard UTC offset!',
            get cur() { return this.deck[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.deck.length)}/${this.deck.length}`; },
            answer(utc) {
                if (this.over) return false;
                const ok = utc === this.cur.utc;
                if (ok) { this.score += 175; this.message = `Spot on! ${this.cur.city} = ${this.cur.utc}`; }
                else this.message = `${this.cur.city} is ${this.cur.utc}.`;
                this.idx++;
                if (this.idx >= this.deck.length) { this.over = true; this.message = `All clocks synced! Score ${this.score}`; }
                else this.choices = makeChoices(this.deck[this.idx]);
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'at-prompt';
                p.textContent = this.over ? 'CLOCKS SYNCED' : `Standard time in ${this.cur.city}?`;
                const g = document.createElement('div'); g.className = 'at-choices';
                if (!this.over) {
                    this.choices.forEach((u) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'at-btn'; b.textContent = u;
                        b.addEventListener('click', () => { beep(this.answer(u) ? 840 : 220, 0.05); onChange(); redraw(); });
                        g.appendChild(b);
                    });
                }
                el.append(p, g);
            },
        };
    },
};
