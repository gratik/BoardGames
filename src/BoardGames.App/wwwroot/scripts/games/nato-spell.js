// NATO Phonetic Alphabet (nato-spell) — 1956 ICAO / NATO radiotelephony spelling drill (B-074).
const WORDS = [
    { ch: 'A', word: 'Alfa', code: '·—', options: ['Alfa', 'Bravo', 'Lima', 'Sierra'] },
    { ch: 'C', word: 'Charlie', code: '—·—·', options: ['Charlie', 'Delta', 'Echo', 'Oscar'] },
    { ch: 'M', word: 'Mike', code: '——', options: ['Kilo', 'Mike', 'November', 'Tango'] },
    { ch: 'Q', word: 'Quebec', code: '——·—', options: ['Papa', 'Quebec', 'Romeo', 'Victor'] },
    { ch: 'W', word: 'Whiskey', code: '·——', options: ['Uniform', 'Whiskey', 'X-ray', 'Yankee'] },
    { ch: 'Z', word: 'Zulu', code: '——··', options: ['Sierra', 'Tango', 'Victor', 'Zulu'] },
];

export function createNatoSpell({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Match each radio call-letter to its official 1956 ICAO/NATO phonetic word.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Copied' : `Call ${idx + 1}/${WORDS.length}`; },
        get over() { return over; },
        get current() { return WORDS[idx]; },
        get message() { return message; },
        guess(word) {
            if (over) return false;
            const cur = WORDS[idx];
            const ok = word === cur.word;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Roger! ${cur.ch} = ${cur.word}.`; }
            else { message = `${cur.ch} is spoken "${cur.word}" over radio.`; }
            if (idx + 1 >= WORDS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = WORDS[idx];
            const badge = document.createElement('div');
            badge.className = 'sc-glyph';
            badge.textContent = mode === 'a' ? cur.ch : cur.code;
            const speak = document.createElement('button');
            speak.type = 'button'; speak.className = 'sc-btn primary'; speak.textContent = '📻 Pronounce';
            speak.addEventListener('click', () => {
                playTone?.(680, 0.08);
                try {
                    if (window.speechSynthesis && mode === 'a') {
                        window.speechSynthesis.cancel();
                        window.speechSynthesis.speak(new SpeechSynthesisUtterance(cur.word));
                    }
                } catch { /* ignore headless */ }
            });
            host.append(badge, speak);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playTone?.(540, 0.06); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'nato-spell',
    name: 'NATO Phonetic',
    tagline: 'Drill the 1956 ICAO/NATO aviation and maritime radiotelephony spelling alphabet.',
    games: { a: 'Letter + Voice', b: 'Morse Key' },
    how: [
        'Every letter A–Z received an unambiguous international spoken code word in 1956.',
        'Use Pronounce (optional browser speech) or Morse Key mode to test your ear.',
        'Clear all six call-signs to close the radio circuit.',
    ],
    controls: 'Click the official NATO/ICAO code word matching the displayed letter.',
    about: 'Based on the 1956 ICAO/NATO international radiotelephony spelling alphabet.',
    create: createNatoSpell,
};
