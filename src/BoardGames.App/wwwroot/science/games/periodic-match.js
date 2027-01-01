// Element Quiz (#242): Retro periodic table symbol identification bench.
const ELEMENTS = [
    { n: 1, s: 'H', name: 'Hydrogen', cat: 'Nonmetal' },
    { n: 2, s: 'He', name: 'Helium', cat: 'Noble Gas' },
    { n: 6, s: 'C', name: 'Carbon', cat: 'Nonmetal' },
    { n: 7, s: 'N', name: 'Nitrogen', cat: 'Nonmetal' },
    { n: 8, s: 'O', name: 'Oxygen', cat: 'Nonmetal' },
    { n: 11, s: 'Na', name: 'Sodium', cat: 'Alkali Metal' },
    { n: 13, s: 'Al', name: 'Aluminium', cat: 'Post-Transition' },
    { n: 14, s: 'Si', name: 'Silicon', cat: 'Metalloid' },
    { n: 17, s: 'Cl', name: 'Chlorine', cat: 'Halogen' },
    { n: 26, s: 'Fe', name: 'Iron', cat: 'Transition Metal' },
    { n: 29, s: 'Cu', name: 'Copper', cat: 'Transition Metal' },
    { n: 47, s: 'Ag', name: 'Silver', cat: 'Transition Metal' },
    { n: 79, s: 'Au', name: 'Gold', cat: 'Transition Metal' },
    { n: 80, s: 'Hg', name: 'Mercury', cat: 'Transition Metal' },
    { n: 82, s: 'Pb', name: 'Lead', cat: 'Post-Transition' },
    { n: 92, s: 'U', name: 'Uranium', cat: 'Actinide' },
];

export const GAME = {
    id: 'periodic-match',
    name: 'Element Quiz',
    like: { name: 'Periodic Table of Elements', year: 1869 },
    tagline: 'Match iconic chemical symbols and atomic numbers across Mendeleev’s glowing card deck!',
    games: { a: '8 Cards', b: 'All 16 Cards' },
    how: [
        'Inspect the element’s atomic number, symbol, and family on the glowing lab card.',
        'Pick the matching element name from the four choices below.',
        'Build a clean streak to maximize your score!',
    ],
    controls: 'Click one of the four element name buttons.',
    about: 'A pocket chemistry quiz honoring Dmitri Mendeleev’s 1869 periodic table.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const shuffled = [...ELEMENTS].sort(() => rng() - 0.5);
        const deck = mode === 'b' ? shuffled : shuffled.slice(0, 8);
        const makeChoices = (el) => {
            const others = ELEMENTS.filter((x) => x.s !== el.s).sort(() => rng() - 0.5).slice(0, 3);
            return [el.name, ...others.map((x) => x.name)].sort(() => rng() - 0.5);
        };
        return {
            deck, idx: 0, streak: 0, score: 0, over: false,
            choices: makeChoices(deck[0]),
            message: 'Identify the chemical element shown!',
            get cur() { return this.deck[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.deck.length)}/${this.deck.length}`; },
            answer(name) {
                if (this.over) return false;
                const ok = name === this.cur.name;
                if (ok) { this.streak++; this.score += 100 + this.streak * 20; this.message = `Correct! ${this.cur.s} is ${this.cur.name}!`; }
                else { this.streak = 0; this.message = `It was ${this.cur.name} (${this.cur.s}).`; }
                this.idx++;
                if (this.idx >= this.deck.length) {
                    this.over = true; this.message = `Deck complete! Final score: ${this.score}`;
                } else {
                    this.choices = makeChoices(this.deck[this.idx]);
                }
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.style.cssText = 'display:grid;place-items:center;gap:0.6rem;width:100%;';
                const card = document.createElement('div'); card.className = 'sc-el-card';
                const c = this.over ? { n: '✓', s: 'LAB', cat: 'Complete' } : this.cur;
                card.innerHTML = `<div class="sc-el-num">${c.n}</div><div class="sc-el-sym">${c.s}</div><div class="sc-el-cat">${c.cat}</div>`;
                const ch = document.createElement('div'); ch.className = 'sc-choices';
                if (!this.over) {
                    this.choices.forEach((name) => {
                        const b = document.createElement('button');
                        b.type = 'button'; b.className = 'sc-btn'; b.textContent = name;
                        b.addEventListener('click', () => {
                            const ok = this.answer(name);
                            beep(ok ? 860 : 240, 0.05);
                            onChange(); redraw();
                        });
                        ch.appendChild(b);
                    });
                }
                wrap.append(card, ch);
                el.appendChild(wrap);
            },
        };
    },
};
