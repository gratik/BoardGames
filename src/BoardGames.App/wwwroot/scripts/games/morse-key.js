// Telegraph Morse (morse-key) — 1838 Samuel Morse & Alfred Vail telegraph code (B-054).
const LETTERS = [
    { ch: 'S', code: '···' },
    { ch: 'O', code: '———' },
    { ch: 'A', code: '·—' },
    { ch: 'N', code: '—·' },
    { ch: 'H', code: '····' },
    { ch: 'R', code: '·—·' },
];

export function createMorseKey({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let over = false;
    let message = 'Decode the pulsing dot-dash telegraph signal into the right letter.';

    function optionsFor(cur) {
        const list = [cur.ch];
        for (const l of LETTERS) {
            if (list.length >= 4) break;
            if (!list.includes(l.ch)) list.push(l.ch);
        }
        return list.sort();
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Sent' : `Signal ${idx + 1}/${LETTERS.length}`; },
        get over() { return over; },
        get current() { return LETTERS[idx]; },
        get message() { return message; },
        guess(ch) {
            if (over) return false;
            const cur = LETTERS[idx];
            const ok = ch === cur.ch;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Copy! ${cur.code} = ${cur.ch}.`; }
            else { message = `${cur.code} decodes to ${cur.ch}.`; }
            if (idx + 1 >= LETTERS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = LETTERS[idx];
            const glyph = document.createElement('div');
            glyph.className = 'sc-glyph';
            glyph.textContent = mode === 'b' ? 'AUDIO' : cur.code;
            const play = document.createElement('button');
            play.type = 'button'; play.className = 'sc-btn primary'; play.textContent = '▶ Sound Telegraph';
            play.addEventListener('click', () => {
                let delay = 0;
                for (const sym of cur.code) {
                    const dur = sym === '—' ? 0.22 : 0.08;
                    setTimeout(() => playTone?.(720, dur), delay);
                    delay += dur * 1000 + 110;
                }
            });
            host.append(glyph, play);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of optionsFor(cur)) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = `Letter ${opt}`;
                b.addEventListener('click', () => { this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'morse-key',
    name: 'Telegraph Morse',
    tagline: 'Decode glowing dot-dash patterns and synthesized straight-key telegraph audio.',
    games: { a: 'Visual + Audio', b: 'Audio Copy' },
    how: [
        'Tap Sound Telegraph to hear short dots (·) and long dashes (—) at 720 Hz.',
        'Visual + Audio displays the pattern; Audio Copy relies strictly on your ear.',
        'Match all six historic telegraph letters to finish the message wire.',
    ],
    controls: 'Click Sound Telegraph to replay the signal, then choose the matching letter.',
    about: 'Inspired by Samuel Morse and Alfred Vail’s 1838 electrical telegraph alphabet.',
    create: createMorseKey,
};
