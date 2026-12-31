// Morse Keyer (#202): Vintage brass telegraph key trainer & decoder.
const MORSE = {
    S: '...', O: '---', H: '....', I: '..', G: '--.', A: '.-', M: '--', E: '.',
    P: '.--.', L: '.-..', Y: '-.--', F: '..-.', U: '..-', N: '-.', T: '-',
};
const PACKS = {
    a: ['S', 'O', 'S', 'H', 'I', 'T', 'E'],
    b: ['G', 'A', 'M', 'E', 'P', 'L', 'A', 'Y'],
};

export const GAME = {
    id: 'morse-keyer',
    name: 'Morse Keyer',
    like: { name: 'Telegraph Key', year: 1844 },
    tagline: 'Tap dots and dashes on a vintage brass key to transmit classic Morse letters and words.',
    games: { a: 'SOS & Basics', b: 'GAMEPLAY' },
    how: [
        'Each round shows a target letter and its Morse dot/dash pattern.',
        'Tap • Dot and — Dash on the brass key to match the pattern.',
        'Click Check / Auto-Send to score +100 and move to the next letter!',
    ],
    controls: 'Tap • Dot, — Dash, Clear, or ▶ Hear to listen to the rhythm.',
    about: 'A vintage telegraph training bench inspired by 1844 brass keys.',
    create({ mode = 'a' } = {}) {
        const letters = PACKS[mode === 'b' ? 'b' : 'a'];
        const state = {
            letters,
            idx: 0,
            input: '',
            score: 0,
            over: false,
            message: 'Tap dots and dashes to match the target letter!',
            get target() { return this.letters[this.idx] ?? ''; },
            get expected() { return MORSE[this.target] ?? ''; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.letters.length)}/${this.letters.length}`; },
            tap(sym) {
                if (this.over) return false;
                this.input += sym;
                if (this.input === this.expected) {
                    this.score += 100;
                    this.idx++;
                    this.input = '';
                    if (this.idx >= this.letters.length) {
                        this.over = true;
                        this.message = `Transmission complete! Score: ${this.score}`;
                    } else {
                        this.message = `Matched! Next letter: ${this.target}`;
                    }
                    return true;
                }
                if (!this.expected.startsWith(this.input)) {
                    this.message = `Mismatch! Expected ${this.expected} — cleared.`;
                    this.input = '';
                    return false;
                }
                this.message = `Keep tapping… ${this.input}`;
                return true;
            },
            mount(el, { onChange, redraw, tone }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'mk-wrap';
                const tgt = document.createElement('div');
                tgt.className = 'mk-target';
                tgt.textContent = this.over ? 'DONE!' : `${this.target}  ${this.expected}`;
                const code = document.createElement('div');
                code.className = 'mk-code';
                code.textContent = this.input || '· · ·';
                const btns = document.createElement('div');
                btns.className = 'mk-btns';

                const dot = document.createElement('button');
                dot.type = 'button'; dot.className = 'mk-key'; dot.textContent = '• DOT';
                dot.addEventListener('click', () => { tone(700, 0.08, 'sine', 0.14); this.tap('.'); onChange(); redraw(); });

                const dash = document.createElement('button');
                dash.type = 'button'; dash.className = 'mk-key'; dash.textContent = '— DASH';
                dash.addEventListener('click', () => { tone(700, 0.22, 'sine', 0.14); this.tap('-'); onChange(); redraw(); });

                const hear = document.createElement('button');
                hear.type = 'button'; hear.className = 'sy-btn'; hear.textContent = '▶ Hear';
                hear.addEventListener('click', () => {
                    let t = 0;
                    for (const ch of this.expected) {
                        const d = ch === '-' ? 220 : 85;
                        setTimeout(() => tone(700, d / 1000, 'sine', 0.13), t);
                        t += d + 110;
                    }
                });

                btns.append(dot, dash, hear);
                wrap.append(tgt, code, btns);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
