// Key Chord (#266): Home-row touch-typing rhythm trainer.
const HOME = ['A', 'S', 'D', 'F', 'J', 'K', 'L'];

export const GAME = {
    id: 'key-chord',
    name: 'Key Chord',
    like: { name: 'Home-Row Key Drill', year: 1981 },
    tagline: 'Tap the glowing amber home-row key in rapid streaks to sharpen your typing rhythm!',
    games: { a: '12 Keys', b: '24 Keys' },
    how: [
        'One keycap on the home-row deck illuminates bright amber.',
        'Click the lit keycap — or press its matching letter on your keyboard!',
        'Chain rapid clean hits to complete the drill with maximum score.',
    ],
    controls: 'Press the lit home-row letter (A–L) or click its keycap.',
    about: 'A tactile nod to early classroom touch-typing keyboards.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const total = mode === 'b' ? 24 : 12;
        const pick = () => HOME[Math.floor(rng() * HOME.length)];
        return {
            total, done: 0, target: pick(), streak: 0, score: 0, over: false,
            message: 'Hit the glowing amber keycap!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            pressKey(k) {
                if (this.over) return false;
                const ok = String(k).toUpperCase() === this.target;
                if (ok) { this.streak++; this.score += 80 + this.streak * 15; this.message = `HIT ${this.target}! ×${this.streak}`; }
                else { this.streak = 0; this.message = `Missed — press ${this.target}!`; }
                this.done++;
                if (this.done >= this.total) { this.over = true; this.message = `Drill complete! Final score: ${this.score}`; }
                else this.target = pick();
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const scr = document.createElement('div'); scr.className = 'tm-screen';
                scr.textContent = this.over ? 'DRILL COMPLETE' : `PRESS: [ ${this.target} ]`;
                const row = document.createElement('div'); row.className = 'tm-keys';
                HOME.forEach((k) => {
                    const b = document.createElement('button'); b.type = 'button';
                    b.className = `tm-key${!this.over && k === this.target ? ' is-lit' : ''}`;
                    b.textContent = k;
                    b.addEventListener('click', () => { beep(this.pressKey(k) ? 800 : 210, 0.04); onChange(); redraw(); });
                    row.appendChild(b);
                });
                el.append(scr, row);
            },
        };
    },
};
