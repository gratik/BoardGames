// Beat Tap (#204): Precision metronome reflex challenge.
export const GAME = {
    id: 'beat-tap',
    name: 'Beat Tap',
    like: { name: 'Electronic Metronome', year: 1979 },
    tagline: 'Lock onto the glowing pulse ring and tap in tight sync to rack up BPM streaks.',
    games: { a: '90 BPM', b: '120 BPM' },
    how: [
        'Watch the amber metronome ring pulse steadily at 90 or 120 BPM.',
        'Tap the cyan button right as the ring flashes amber for +100 Perfect!',
        'Complete 12 beats to finish the round and lock in your best score.',
    ],
    controls: 'Click/tap TAP ON BEAT right as the ring lights amber.',
    about: 'An original rhythm timing challenge celebrating pocket quartz metronomes.',
    create({ mode = 'a' } = {}) {
        const bpm = mode === 'b' ? 120 : 90;
        const period = 60000 / bpm;
        let timer = null;
        let lastBeat = 0;

        const state = {
            bpm,
            beatsLeft: 12,
            streak: 0,
            score: 0,
            lit: false,
            over: false,
            message: `Start and tap right on the ${bpm} BPM pulse!`,
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Beats ${this.beatsLeft}`; },
            stop() {
                if (timer) { clearInterval(timer); timer = null; }
            },
            tap(now = Date.now()) {
                if (this.over || this.beatsLeft <= 0) return false;
                const diff = lastBeat ? Math.abs(now - lastBeat) : period * 0.5;
                const err = Math.min(diff, Math.abs(period - diff));
                if (err < 140) {
                    this.streak++;
                    this.score += 100 + this.streak * 10;
                    this.message = `PERFECT! ×${this.streak}`;
                } else if (err < 250) {
                    this.streak = 0;
                    this.score += 50;
                    this.message = 'Good timing! +50';
                } else {
                    this.streak = 0;
                    this.score += 10;
                    this.message = 'Off beat — watch the flash!';
                }
                this.beatsLeft--;
                if (this.beatsLeft <= 0) {
                    this.over = true;
                    this.stop();
                    this.message = `Set complete! Final score: ${this.score}`;
                }
                return true;
            },
            mount(el, { onChange, redraw, tone }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'bt-wrap';
                const ring = document.createElement('div');
                ring.className = `bt-ring${this.lit ? ' is-beat' : ''}`;
                ring.textContent = `${this.bpm} BPM`;

                const tapBtn = document.createElement('button');
                tapBtn.type = 'button';
                tapBtn.className = 'bt-tap';
                tapBtn.textContent = timer ? 'TAP ON BEAT' : '▶ START PULSE';
                tapBtn.addEventListener('click', () => {
                    if (!timer && !this.over) {
                        lastBeat = Date.now();
                        this.lit = true;
                        tone(880, 0.06, 'sine', 0.14);
                        timer = setInterval(() => {
                            lastBeat = Date.now();
                            this.lit = true;
                            tone(880, 0.05, 'sine', 0.12);
                            redraw();
                            setTimeout(() => { this.lit = false; redraw(); }, 130);
                        }, period);
                        redraw();
                        return;
                    }
                    if (this.tap(Date.now())) {
                        tone(this.streak > 0 ? 1174 : 392, 0.07, 'triangle', 0.14);
                        onChange();
                        redraw();
                    }
                });

                wrap.append(ring, tapBtn);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
