// Hue Clash (#234): Stroop-effect ink-colour vs word speed gauntlet.
const COLORS = [
    { name: 'RED', hex: '#ef4444', shape: '●' },
    { name: 'BLUE', hex: '#3b82f6', shape: '■' },
    { name: 'GREEN', hex: '#22c55e', shape: '▲' },
    { name: 'AMBER', hex: '#fbbf24', shape: '◆' },
];

export const GAME = {
    id: 'color-clash',
    name: 'Hue Clash',
    like: { name: 'Stroop Color Test', year: 1935 },
    tagline: 'Tap the button matching the INK colour — ignore what the word says!',
    games: { a: '12 Prompts', b: '20 Prompts' },
    how: [
        'A colour word appears printed in a mismatched glowing ink.',
        'Ignore the word text — tap the button matching the actual INK colour!',
        'Build a streak for faster high-score climbs.',
    ],
    controls: 'Click/tap the button naming the INK colour shown.',
    about: 'A brisk arcade twist on John Ridley Stroop’s classic 1935 cognition test.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const total = mode === 'b' ? 20 : 12;
        const pick = () => {
            const word = COLORS[Math.floor(rng() * 4)];
            const ink = COLORS[Math.floor(rng() * 4)];
            return { word: word.name, ink: ink.name, hex: ink.hex };
        };
        return {
            total, done: 0, streak: 0, cur: pick(), score: 0, over: false,
            message: 'Tap the INK colour — ignore the word!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            answer(name) {
                if (this.over) return false;
                const ok = name === this.cur.ink;
                if (ok) { this.streak++; this.score += 100 + this.streak * 15; this.message = `Correct! ×${this.streak}`; }
                else { this.streak = 0; this.message = `Oops — ink was ${this.cur.ink}!`; }
                this.done++;
                if (this.done >= this.total) {
                    this.over = true;
                    this.message = `Set complete! Final score: ${this.score}`;
                } else {
                    this.cur = pick();
                }
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'hc-wrap';
                const word = document.createElement('div');
                word.className = 'hc-word';
                word.textContent = this.over ? 'DONE!' : this.cur.word;
                word.style.color = this.over ? '#fde68a' : this.cur.hex;
                const bar = document.createElement('div'); bar.className = 'hc-bar';
                const fill = document.createElement('div'); fill.className = 'hc-fill';
                fill.style.width = `${Math.round(((this.total - this.done) / this.total) * 100)}%`;
                bar.appendChild(fill);
                const btns = document.createElement('div'); btns.className = 'hc-btns';
                COLORS.forEach((c) => {
                    const b = document.createElement('button');
                    b.type = 'button'; b.className = 'hc-btn';
                    b.style.background = c.hex; b.textContent = `${c.shape} ${c.name}`;
                    b.setAttribute('aria-label', `${c.name} ink`);
                    b.disabled = this.over;
                    b.addEventListener('click', () => {
                        const ok = this.answer(c.name);
                        beep(ok ? 820 : 220, 0.05);
                        onChange(); redraw();
                    });
                    btns.appendChild(b);
                });
                wrap.append(word, bar, btns);
                el.appendChild(wrap);
            },
        };
    },
};
