// Meridian Hop (#292): Match classic board games & monuments to their birthplace continent.
const ORIGINS = [
    { item: 'Senet & Mehen (c. 3100 BCE)', place: 'Africa' },
    { item: 'Go & Xiangqi (c. 500 BCE)', place: 'Asia' },
    { item: 'Hnefatafl & Brandubh', place: 'Europe' },
    { item: 'Patolli (Aztec)', place: 'North America' },
    { item: 'Mū Tōrere (Māori)', place: 'Oceania' },
    { item: 'Pachisi & Carrom', place: 'Asia' },
];
const CONTINENTS = ['Africa', 'Asia', 'Europe', 'North America', 'Oceania'];

export const GAME = {
    id: 'meridian-hop',
    name: 'Meridian Hop',
    like: { name: 'Board Games World Atlas', year: 1570 },
    tagline: 'Trace iconic ancient games and classics straight back to their homeland continent!',
    games: { a: '4 Origins', b: 'All 6 Origins' },
    how: ['Read the historic game or tradition shown.', 'Choose the continent where it originated.', 'Connect board game history across the whole globe!'],
    controls: 'Click the matching homeland continent button.',
    about: 'Celebrating Abraham Ortelius’s 1570 atlas tradition and Board Games OS’s own World Tour.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const shuffled = [...ORIGINS].sort(() => rng() - 0.5);
        const deck = mode === 'b' ? shuffled : shuffled.slice(0, 4);
        return {
            deck, idx: 0, score: 0, over: false,
            message: 'Where did this classic game originate?',
            get cur() { return this.deck[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.deck.length)}/${this.deck.length}`; },
            answer(cont) {
                if (this.over) return false;
                const ok = cont === this.cur.place;
                if (ok) { this.score += 175; this.message = `Correct! ${this.cur.place}!`; }
                else this.message = `Origin: ${this.cur.place}.`;
                this.idx++;
                if (this.idx >= this.deck.length) { this.over = true; this.message = `Tour complete! Score ${this.score}`; }
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'at-prompt';
                p.textContent = this.over ? 'EXPEDITION COMPLETE' : this.cur.item;
                const g = document.createElement('div'); g.className = 'at-choices';
                if (!this.over) {
                    CONTINENTS.forEach((c) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'at-btn'; b.textContent = c;
                        b.addEventListener('click', () => { beep(this.answer(c) ? 840 : 220, 0.05); onChange(); redraw(); });
                        g.appendChild(b);
                    });
                }
                el.append(p, g);
            },
        };
    },
};
