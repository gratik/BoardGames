// Colour Mix (#283): Additive RGB phosphor colour matcher.
export const GAME = {
    id: 'color-mix',
    name: 'Colour Mix',
    like: { name: 'Additive RGB Color Mixing', year: 1861 },
    tagline: 'Dial Red, Green, and Blue phosphor channels until your swatch melts into the target hue!',
    games: { a: '5 Swatches', b: 'Fine Match' },
    how: [
        'Compare the left target swatch with your live mixed swatch on the right.',
        'Drag R, G, and B sliders (0–255) to blend additive light.',
        'Press Match Swatch — lower colour distance awards up to +300 points!',
    ],
    controls: 'Adjust R, G, B sliders · click Match Swatch.',
    about: 'Honoring James Clerk Maxwell’s 1861 three-colour additive light demonstration.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const roll = () => ({
            r: Math.floor(rng() * 10) * 28,
            g: Math.floor(rng() * 10) * 28,
            b: Math.floor(rng() * 10) * 28,
        });
        return {
            target: roll(), r: 120, g: 120, b: 120, round: 1, total: 5, score: 0, over: false,
            message: 'Mix R, G, and B to match the left swatch!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.round, this.total)}/${this.total}`; },
            get diff() {
                return Math.abs(this.r - this.target.r) + Math.abs(this.g - this.target.g) + Math.abs(this.b - this.target.b);
            },
            submit() {
                if (this.over) return 0;
                const d = this.diff;
                const pts = d < 35 ? 300 : d < 90 ? 200 : Math.max(25, 160 - Math.round(d / 3));
                this.score += pts;
                this.message = d < 35 ? `EXACT BLEND! (Δ${d}) +${pts}` : `Close! Distance Δ${d} (+${pts})`;
                this.round++;
                if (this.round > this.total) { this.over = true; this.message = `Studio complete! Score ${this.score}`; }
                else this.target = roll();
                void mode;
                return pts;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const pair = document.createElement('div'); pair.className = 'st-row'; pair.style.gap = '1.25rem';
                const tSw = document.createElement('div'); tSw.className = 'st-swatch';
                tSw.setAttribute('role', 'img');
                tSw.setAttribute('aria-label', `Target colour: red ${this.target.r}, green ${this.target.g}, blue ${this.target.b}`);
                tSw.style.background = `rgb(${this.target.r},${this.target.g},${this.target.b})`;
                const mSw = document.createElement('div'); mSw.className = 'st-swatch';
                mSw.setAttribute('role', 'img');
                mSw.setAttribute('aria-label', `Your mixed colour: red ${this.r}, green ${this.g}, blue ${this.b}`);
                mSw.style.background = `rgb(${this.r},${this.g},${this.b})`;
                pair.append(tSw, mSw);

                const sliders = document.createElement('div'); sliders.className = 'st-row';
                const names = { r: 'Red ●', g: 'Green ▲', b: 'Blue ■' };
                ['r', 'g', 'b'].forEach((k) => {
                    const l = document.createElement('label'); l.className = 'st-slider';
                    l.innerHTML = `${names[k]} <span>${this[k]}</span> <input type="range" min="0" max="255" value="${this[k]}" aria-label="${names[k]} channel">`;
                    const inp = l.querySelector('input');
                    const readout = l.querySelector('span');
                    inp.addEventListener('input', () => {
                        this[k] = Number(inp.value);
                        readout.textContent = String(this[k]);
                        mSw.style.background = `rgb(${this.r},${this.g},${this.b})`;
                        mSw.setAttribute('aria-label', `Your mixed colour: red ${this.r}, green ${this.g}, blue ${this.b}`);
                    });
                    sliders.appendChild(l);
                });
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'st-btn primary';
                btn.textContent = 'Match Swatch'; btn.disabled = this.over;
                btn.addEventListener('click', () => { beep(this.submit() >= 200 ? 860 : 420, 0.05); onChange(); redraw(); });
                el.append(pair, sliders, btn);
            },
        };
    },
};
