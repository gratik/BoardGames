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
    let wpm = 15;
    let typed = '';
    let over = false;
    let message = 'Decode the pulsing dot-dash telegraph signal into the right letter.';

    function timing(speedWpm = wpm) {
        const dotMs = Math.round(1200 / Math.max(8, Math.min(28, speedWpm)));
        return { dotMs, dashMs: dotMs * 3, gapMs: dotMs };
    }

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
        get wpm() { return wpm; },
        setWpm(v) { wpm = Math.max(8, Math.min(28, Number(v) || 15)); },
        get typed() { return typed; },
        get message() { return message; },
        keySymbol(sym) {
            if (over || (sym !== '·' && sym !== '—')) return false;
            typed += sym;
            const target = LETTERS[idx].code;
            if (!target.startsWith(typed)) {
                typed = '';
                message = `Key mismatch — try echoing ${mode === 'b' ? 'the signal' : target}.`;
                return false;
            }
            if (typed === target) {
                typed = '';
                return this.guess(LETTERS[idx].ch);
            }
            message = `Keyed: ${typed}`;
            return true;
        },
        guess(ch) {
            if (over) return false;
            typed = '';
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

            const speedWrap = document.createElement('label');
            speedWrap.style.cssText = 'display:flex;align-items:center;gap:0.5rem;font-size:0.78rem;color:#cbd5e1;justify-content:center;';
            const speedText = document.createElement('span');
            speedText.textContent = `Speed: ${wpm} WPM`;
            const slider = document.createElement('input');
            slider.type = 'range'; slider.min = '8'; slider.max = '28'; slider.value = String(wpm);
            slider.setAttribute('aria-label', 'Telegraph speed in words per minute');
            slider.addEventListener('input', () => { wpm = Number(slider.value); speedText.textContent = `Speed: ${wpm} WPM`; });
            speedWrap.append(speedText, slider);

            const play = document.createElement('button');
            play.type = 'button'; play.className = 'sc-btn primary'; play.textContent = '▶ Sound Telegraph';
            play.addEventListener('click', () => {
                const { dotMs, dashMs, gapMs } = timing(wpm);
                let delay = 0;
                for (const sym of cur.code) {
                    const durMs = sym === '—' ? dashMs : dotMs;
                    setTimeout(() => playTone?.(720, durMs / 1000), delay);
                    delay += durMs + gapMs;
                }
            });

            const keyRow = document.createElement('div');
            keyRow.style.cssText = 'display:flex;gap:0.5rem;justify-content:center;';
            const dotBtn = document.createElement('button');
            dotBtn.type = 'button'; dotBtn.className = 'sc-btn'; dotBtn.textContent = '· Dot (F)';
            const dashBtn = document.createElement('button');
            dashBtn.type = 'button'; dashBtn.className = 'sc-btn'; dashBtn.textContent = '— Dash (J)';
            dotBtn.addEventListener('click', () => { playTone?.(720, timing(wpm).dotMs / 1000); this.keySymbol('·'); redraw(); });
            dashBtn.addEventListener('click', () => { playTone?.(720, timing(wpm).dashMs / 1000); this.keySymbol('—'); redraw(); });
            keyRow.append(dotBtn, dashBtn);

            host.append(glyph, speedWrap, play);
            if (!over) host.append(keyRow);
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
