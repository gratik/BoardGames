// Reaction Lab (#230): F1-style 5-red-light starting gantry reaction timer.
export const GAME = {
    id: 'reaction-lab',
    name: 'Reaction Lab',
    like: { name: 'F1 Starting Lights', year: 1995 },
    tagline: 'Wait for all five red gantry lights to switch green, then slam the trigger in record milliseconds!',
    games: { a: '5 Heats', b: 'Sudden Death' },
    how: [
        'Press Start Heat to light all five red starting gantry bulbs one by one.',
        'The moment the gantry flips GREEN, tap or press Space as fast as humanly possible!',
        'Reacting early counts as a false start (+250 ms penalty).',
    ],
    controls: 'Click/tap the trigger button or press Space when the gantry turns green.',
    about: 'A motorsport reflex bench inspired by classic starting-light gantries.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const maxHeats = mode === 'b' ? 3 : 5;
        let timer = null;
        return {
            phase: 'idle', // idle | wait | go
            heat: 1, maxHeats, times: [], lights: 0, goAt: 0, score: 0, over: false,
            message: 'Press Launch Heat to begin!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Heat ${Math.min(this.heat, this.maxHeats)}/${this.maxHeats}`; },
            stop() { if (timer) { clearTimeout(timer); timer = null; } },
            startHeat(now = Date.now()) {
                this.stop();
                this.phase = 'wait'; this.lights = 5; this.goAt = now + 1200 + Math.floor(rng() * 1400);
                this.message = 'Hold… wait for GREEN!';
                timer = setTimeout(() => {
                    this.phase = 'go'; this.goAt = Date.now();
                    this.message = 'GO! TAP NOW!';
                }, Math.max(200, this.goAt - now));
            },
            trigger(now = Date.now()) {
                if (this.over) return null;
                if (this.phase === 'idle') { this.startHeat(now); return 'started'; }
                let ms = 0;
                if (this.phase === 'wait') {
                    this.stop();
                    ms = 550;
                    this.message = 'False start! +550ms penalty.';
                } else {
                    ms = Math.max(80, now - this.goAt);
                    this.message = `Reaction: ${ms} ms!`;
                }
                this.times.push(ms);
                this.score += Math.max(20, 600 - ms);
                this.phase = 'idle'; this.lights = 0;
                this.heat++;
                if (this.heat > this.maxHeats) {
                    const avg = Math.round(this.times.reduce((a, b) => a + b, 0) / this.times.length);
                    this.over = true;
                    this.message = `Done! Avg reaction: ${avg} ms · Score ${this.score}`;
                }
                return ms;
            },
            act() { return this.trigger(Date.now()); },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'rl-wrap';
                const gantry = document.createElement('div');
                gantry.className = 'rl-gantry';
                for (let i = 0; i < 5; i++) {
                    const l = document.createElement('div');
                    l.className = `rl-lamp${this.phase === 'go' ? ' is-go' : this.phase === 'wait' ? ' is-red' : ''}`;
                    gantry.appendChild(l);
                }
                const btn = document.createElement('button');
                btn.type = 'button';
                btn.className = 'rl-pad';
                btn.textContent = this.over ? 'COMPLETE' : this.phase === 'idle' ? '▶ LAUNCH HEAT' : this.phase === 'wait' ? 'WAIT…' : 'HIT NOW!';
                btn.addEventListener('click', () => {
                    const res = this.trigger(Date.now());
                    beep(res === 'started' ? 420 : this.phase === 'go' ? 980 : 660, 0.06);
                    if (res === 'started') {
                        const waitRefresh = setInterval(() => {
                            if (this.phase === 'go' || this.phase === 'idle' || this.over) { clearInterval(waitRefresh); redraw(); }
                        }, 40);
                    }
                    onChange(); redraw();
                });
                wrap.append(gantry, btn);
                el.appendChild(wrap);
            },
        };
    },
};
