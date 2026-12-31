// Chime Memory (#200): 1978-style 4-pad colour & tone sequence memory toy.
const PADS = [
    { id: 0, label: 'C4', col: '#16a34a', freq: 261.63 },
    { id: 1, label: 'E4', col: '#dc2626', freq: 329.63 },
    { id: 2, label: 'G4', col: '#ca8a04', freq: 392.0 },
    { id: 3, label: 'C5', col: '#2563eb', freq: 523.25 },
];

export const GAME = {
    id: 'chime-memory',
    name: 'Chime Memory',
    like: { name: 'Simon', year: 1978 },
    tagline: 'Repeat growing four-pad colour and chime sequences as the tempo climbs.',
    games: { a: 'Classic', b: 'Fast Tempo' },
    how: [
        'Watch and listen as the four glowing pads play a sequence.',
        'Repeat the exact order by clicking or tapping each coloured pad.',
        'Every cleared round adds one new note — reach round 12 to master it!',
    ],
    controls: 'Click/tap the four colour pads in sequence.',
    about: 'An original homage to 1978 pocket memory chime toys.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const fast = mode === 'b';
        const seq = [Math.floor(rng() * 4)];
        const state = {
            seq,
            idx: 0,
            round: 1,
            score: 0,
            over: false,
            lit: -1,
            message: 'Press Play Sequence or tap the flashing pad!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Step ${this.seq.length}`; },
            press(pad) {
                if (this.over) return { ok: false };
                if (this.seq[this.idx] === pad) {
                    this.idx++;
                    this.score += 20;
                    if (this.idx >= this.seq.length) {
                        this.idx = 0;
                        this.score += 50;
                        this.seq.push(Math.floor(rng() * 4));
                        this.round = this.seq.length;
                        this.message = `Nice! Now ${this.seq.length} chimes!`;
                        return { ok: true, nextRound: true };
                    }
                    this.message = `Good — ${this.seq.length - this.idx} left!`;
                    return { ok: true, nextRound: false };
                }
                this.over = true;
                this.message = `Oops! Reached step ${this.seq.length} (Score ${this.score}).`;
                return { ok: false };
            },
            mount(el, { onChange, redraw, tone }) {
                el.innerHTML = '';
                const grid = document.createElement('div');
                grid.className = 'cm-grid';
                const playSeq = () => {
                    const stepMs = fast ? 360 : 540;
                    this.seq.forEach((p, i) => {
                        setTimeout(() => {
                            this.lit = p;
                            tone(PADS[p].freq, 0.24, 'triangle', 0.16);
                            redraw();
                            setTimeout(() => { this.lit = -1; redraw(); }, Math.floor(stepMs * 0.6));
                        }, 200 + i * stepMs);
                    });
                };
                PADS.forEach((p) => {
                    const b = document.createElement('button');
                    b.type = 'button';
                    b.className = `cm-pad${this.lit === p.id ? ' is-lit' : ''}`;
                    b.style.background = p.col;
                    b.style.color = '#fff';
                    b.textContent = p.label;
                    b.addEventListener('click', () => {
                        tone(p.freq, 0.2, 'triangle', 0.15);
                        const res = this.press(p.id);
                        this.lit = p.id;
                        redraw();
                        setTimeout(() => { this.lit = -1; redraw(); }, 180);
                        if (res.nextRound) setTimeout(playSeq, 420);
                        onChange();
                    });
                    grid.appendChild(b);
                });
                const wrap = document.createElement('div');
                wrap.style.cssText = 'display:grid;gap:0.75rem;place-items:center;width:100%;';
                const playBtn = document.createElement('button');
                playBtn.type = 'button';
                playBtn.className = 'sy-btn';
                playBtn.textContent = '▶ Replay Sequence';
                playBtn.addEventListener('click', playSeq);
                wrap.appendChild(grid);
                wrap.appendChild(playBtn);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
