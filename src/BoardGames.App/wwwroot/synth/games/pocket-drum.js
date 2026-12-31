// Pocket Drum (#201): 1980-style 8-step analogue beatbox sequencer.
const TRACKS = [
    { name: 'Kick', freq: 110 },
    { name: 'Snare', freq: 240 },
    { name: 'Hat', freq: 880 },
    { name: 'Clap', freq: 520 },
];

export const GAME = {
    id: 'pocket-drum',
    name: 'Pocket Drum',
    like: { name: 'TR-808', year: 1980 },
    tagline: 'Program crisp 8-step kick, snare, hat, and clap loops on a glowing amber drum machine.',
    games: { a: 'Funk Beat', b: 'Disco 4/4' },
    how: [
        'Click any pad in the 8-step grid to toggle Kick, Snare, Hat, or Clap.',
        'Press Play Loop to hear your beat repeat at 120 BPM.',
        'Experiment with both built-in groove presets or craft your own!',
    ],
    controls: 'Click step pads to toggle · Play / Stop runs the 8-step loop.',
    about: 'A pocket tribute to classic 1980 programmable rhythm boxes.',
    create({ mode = 'a' } = {}) {
        const pattern = mode === 'b'
            ? [
                [1, 0, 1, 0, 1, 0, 1, 0],
                [0, 0, 1, 0, 0, 0, 1, 0],
                [1, 1, 1, 1, 1, 1, 1, 1],
                [0, 0, 1, 0, 0, 0, 1, 1],
            ]
            : [
                [1, 0, 0, 1, 1, 0, 0, 0],
                [0, 0, 1, 0, 0, 0, 1, 0],
                [1, 1, 1, 1, 1, 1, 1, 1],
                [0, 0, 0, 0, 0, 0, 1, 0],
            ];
        let timer = null;
        const state = {
            pattern,
            step: 0,
            playing: false,
            score: 0,
            over: false,
            message: 'Press ▶ Play Loop or toggle any amber step pad!',
            get scoreLabel() { return 'Beats'; },
            get roundLabel() { return `Step ${this.step + 1}/8`; },
            toggle(r, c) {
                this.pattern[r][c] ^= 1;
                return this.pattern[r][c];
            },
            activeCount() {
                let n = 0;
                for (const row of this.pattern) for (const x of row) n += x;
                return n;
            },
            stop() {
                this.playing = false;
                if (timer) { clearInterval(timer); timer = null; }
            },
            mount(el, { onChange, redraw, tone }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'dr-wrap';
                TRACKS.forEach((tr, r) => {
                    const row = document.createElement('div');
                    row.className = 'dr-row';
                    const lbl = document.createElement('span');
                    lbl.className = 'dr-label';
                    lbl.textContent = tr.name;
                    row.appendChild(lbl);
                    for (let c = 0; c < 8; c++) {
                        const b = document.createElement('button');
                        b.type = 'button';
                        b.className = `dr-step${this.pattern[r][c] ? ' is-on' : ''}${this.playing && this.step === c ? ' is-now' : ''}`;
                        b.setAttribute('aria-label', `${tr.name} step ${c + 1}`);
                        b.addEventListener('click', () => {
                            if (this.toggle(r, c)) tone(tr.freq, 0.08, r === 0 ? 'sine' : 'square', 0.08);
                            redraw();
                        });
                        row.appendChild(b);
                    }
                    wrap.appendChild(row);
                });
                const ctl = document.createElement('div');
                ctl.style.cssText = 'display:flex;justify-content:center;gap:0.5rem;margin-top:0.5rem;';
                const play = document.createElement('button');
                play.type = 'button';
                play.className = 'sy-btn primary';
                play.textContent = this.playing ? '■ Stop Loop' : '▶ Play Loop';
                play.addEventListener('click', () => {
                    if (this.playing) {
                        this.stop();
                        this.message = 'Paused.';
                        redraw();
                    } else {
                        this.playing = true;
                        this.message = 'Playing 8-step loop (120 BPM)!';
                        timer = setInterval(() => {
                            this.step = (this.step + 1) % 8;
                            this.score++;
                            TRACKS.forEach((tr, r) => {
                                if (this.pattern[r][this.step]) tone(tr.freq, r === 0 ? 0.14 : 0.06, r === 0 ? 'sine' : 'triangle', 0.11);
                            });
                            onChange();
                            redraw();
                        }, 250);
                        redraw();
                    }
                });
                ctl.appendChild(play);
                wrap.appendChild(ctl);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
