// Tempo Match (#301): Match a pulsing metronome groove on a brass BPM dial.
export const GAME = {
    id: 'tempo-match',
    name: 'Tempo Match',
    like: { name: 'Mälzel Metronome', year: 1815 },
    tagline: 'Listen to the steady brass metronome tick and slide the BPM dial right onto its true tempo!',
    games: { a: '4 Tempos', b: 'Fine BPM' },
    how: ['Click ▶ Hear Pulse to listen to six crisp metronome ticks.', 'Drag the BPM slider (60–160 BPM) to match the speed you heard.', 'Press Lock BPM — tight matches earn up to +300 points!'],
    controls: 'Click ▶ Hear Pulse · adjust BPM slider · click Lock BPM.',
    about: 'Honoring Johann Mälzel’s iconic 1815 pyramidal clockwork metronome.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const total = mode === 'b' ? 6 : 4;
        const roll = () => 60 + Math.floor(rng() * 11) * 10;
        return {
            target: roll(), guess: 100, done: 0, total, score: 0, over: false,
            message: 'Hear the metronome pulse, then dial the BPM!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            lock() {
                if (this.over) return 0;
                const err = Math.abs(this.guess - this.target);
                const pts = Math.max(25, 300 - err * 6);
                this.score += pts;
                this.message = `Target was ${this.target} BPM (off by ${err}) +${pts}`;
                this.done++;
                if (this.done >= this.total) { this.over = true; this.message = `Tempo session complete! Score ${this.score}`; }
                else this.target = roll();
                return pts;
            },
            mount(el, { onChange, redraw, playFreq }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'th-prompt';
                p.textContent = this.over ? 'SESSION COMPLETE' : `Your Dial: ${this.guess} BPM`;
                const hear = document.createElement('button'); hear.type = 'button'; hear.className = 'th-btn';
                hear.textContent = '▶ Hear Pulse'; hear.disabled = this.over;
                hear.addEventListener('click', () => {
                    const step = 60 / this.target;
                    for (let i = 0; i < 5; i++) playFreq(i === 0 ? 880 : 620, i * step, 0.05);
                });
                const row = document.createElement('div'); row.className = 'th-row';
                const lbl = document.createElement('label'); lbl.className = 'th-slider';
                lbl.innerHTML = `BPM <input type="range" min="60" max="160" step="5" value="${this.guess}">`;
                const inp = lbl.querySelector('input');
                inp.addEventListener('input', () => { this.guess = Number(inp.value); p.textContent = `Your Dial: ${this.guess} BPM`; });
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'th-btn primary';
                btn.textContent = 'Lock BPM'; btn.disabled = this.over;
                btn.addEventListener('click', () => { this.lock(); onChange(); redraw(); });
                row.append(lbl, btn); el.append(p, hear, row);
            },
        };
    },
};
