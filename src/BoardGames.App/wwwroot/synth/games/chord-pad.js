// Chord Pad (#203): 1983-style mini polyphonic chord & melody pocket synthesizer.
const KEYS = [
    ['C', 261.63], ['D', 293.66], ['E', 329.63], ['F', 349.23],
    ['G', 392.00], ['A', 440.00], ['B', 493.88], ['C5', 523.25],
];
const CHORDS = {
    C: [261.63, 329.63, 392.00],
    F: [349.23, 440.00, 523.25],
    G: [392.00, 493.88, 587.33],
    Am: [220.00, 261.63, 329.63],
};

export const GAME = {
    id: 'chord-pad',
    name: 'Chord Pad',
    like: { name: 'VL-Tone / Mini Synth', year: 1983 },
    tagline: 'Play warm 1980s chords and melodies on an eight-key pocket synthesizer.',
    games: { a: 'Triangle Synth', b: 'Square Retro' },
    how: [
        'Tap any white key (C4–C5) to play a single melody note.',
        'Tap a chord button (C, F, G, Am) to strum a three-note polyphonic triad!',
        'Switch between warm Triangle and crisp 8-bit Square modes anytime.',
    ],
    controls: 'Click keys or chord buttons to play freely.',
    about: 'A miniature desk synthesizer inspired by 1980s pocket keyboards.',
    create({ mode = 'a' } = {}) {
        const wave = mode === 'b' ? 'square' : 'triangle';
        const state = {
            score: 0,
            lastNote: 'Ready',
            over: false,
            message: `Playing ${wave} wave — strum a chord or melody!`,
            get scoreLabel() { return 'Notes'; },
            get roundLabel() { return this.lastNote; },
            playNote(label) { this.score++; this.lastNote = label; },
            mount(el, { onChange, tone }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'cp-wrap';
                const cr = document.createElement('div');
                cr.className = 'cp-chords';
                for (const [name, freqs] of Object.entries(CHORDS)) {
                    const b = document.createElement('button');
                    b.type = 'button'; b.className = 'sy-btn primary'; b.textContent = name;
                    b.addEventListener('click', () => {
                        freqs.forEach((f) => tone(f, 0.45, wave, 0.08));
                        this.playNote(`${name} chord`);
                        onChange();
                    });
                    cr.appendChild(b);
                }
                const kr = document.createElement('div');
                kr.className = 'cp-keys';
                for (const [lbl, freq] of KEYS) {
                    const k = document.createElement('button');
                    k.type = 'button'; k.className = 'cp-key'; k.textContent = lbl;
                    k.addEventListener('click', () => {
                        tone(freq, 0.32, wave, 0.12);
                        this.playNote(lbl);
                        onChange();
                    });
                    kr.appendChild(k);
                }
                wrap.append(cr, kr);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
