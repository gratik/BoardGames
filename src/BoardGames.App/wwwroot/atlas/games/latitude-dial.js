// Latitude Dial (#293): Interactive 3D brass-rimmed globe latitude estimation game.
const CITIES = [
    { name: 'Reykjavík', lat: 64 },
    { name: 'London', lat: 51 },
    { name: 'Cairo', lat: 30 },
    { name: 'Singapore', lat: 1 },
    { name: 'Rio de Janeiro', lat: -23 },
    { name: 'Sydney', lat: -34 },
];

export const GAME = {
    id: 'latitude-dial',
    name: 'Latitude Dial',
    like: { name: 'Terrestrial Brass Globe', year: 1492 },
    tagline: 'Slide the brass pointer along our rotatable 3D globe to place each world city near its true latitude!',
    games: { a: '4 Cities', b: 'All 6 Cities' },
    how: [
        'Drag the Latitude slider (−60° S to +70° N) to move the glowing gold ring across the 3D globe.',
        'Right-drag (or click 🔄 Rotate) anytime to spin the brass globe 360°!',
        'Press Lock Latitude — closer estimates earn up to +300 points.',
    ],
    controls: 'Adjust Latitude slider · Right-drag or 🔄 Rotate spins the 3D globe · R resets.',
    about: 'Inspired by Martin Behaim’s 1492 Erdapfel terrestrial globe.',
    create({ mode = 'a' } = {}) {
        const list = mode === 'b' ? CITIES : CITIES.slice(0, 4);
        return {
            list, idx: 0, guess: 20, score: 0, over: false,
            message: `Set latitude for ${list[0].name} and click Lock!`,
            get cur() { return this.list[Math.min(this.idx, this.list.length - 1)]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.list.length)}/${this.list.length}`; },
            lock() {
                if (this.over) return 0;
                const err = Math.abs(this.guess - this.cur.lat);
                const pts = Math.max(25, 300 - err * 6);
                this.score += pts;
                this.message = `${this.cur.name} is at ${this.cur.lat}° (off by ${err}°) +${pts}`;
                this.idx++;
                if (this.idx >= this.list.length) { this.over = true; this.message = `Globe expedition complete! Score ${this.score}`; }
                return pts;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'at-prompt';
                p.textContent = this.over ? 'EXPEDITION COMPLETE' : `${this.cur.name} · ${this.guess}°`;
                const row = document.createElement('div'); row.className = 'at-row';
                const lbl = document.createElement('label'); lbl.className = 'at-slider';
                lbl.innerHTML = `Lat <input type="range" min="-60" max="70" value="${this.guess}">`;
                const inp = lbl.querySelector('input');
                inp.addEventListener('input', () => { this.guess = Number(inp.value); p.textContent = `${this.cur.name} · ${this.guess}°`; });
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'at-btn primary'; btn.textContent = 'Lock Latitude'; btn.disabled = this.over;
                btn.addEventListener('click', () => { beep(this.lock() >= 200 ? 860 : 420, 0.05); onChange(); redraw(); });
                row.append(lbl, btn); el.append(p, row);
            },
        };
    },
};
