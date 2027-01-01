// Elder Futhark Runes (rune-stone) — c. 150 CE carved Nordic & Germanic alphabet (B-057).
const RUNES = [
    { sym: 'ᚠ', name: 'Fehu (F)', meaning: 'Cattle / Wealth', options: ['Fehu (F)', 'Ansuz (A)', 'Raido (R)', 'Sowilo (S)'] },
    { sym: 'ᚨ', name: 'Ansuz (A)', meaning: 'Breath / Voice', options: ['Fehu (F)', 'Ansuz (A)', 'Algiz (Z)', 'Tiwaz (T)'] },
    { sym: 'ᚱ', name: 'Raido (R)', meaning: 'Journey / Ride', options: ['Raido (R)', 'Sowilo (S)', 'Berkano (B)', 'Fehu (F)'] },
    { sym: 'ᛊ', name: 'Sowilo (S)', meaning: 'Sun / Light', options: ['Sowilo (S)', 'Tiwaz (T)', 'Ansuz (A)', 'Algiz (Z)'] },
    { sym: 'ᛏ', name: 'Tiwaz (T)', meaning: 'Spear / Sky Arrow', options: ['Tiwaz (T)', 'Raido (R)', 'Fehu (F)', 'Berkano (B)'] },
];

export function createRuneStone({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let over = false;
    let message = 'Match each carved Elder Futhark stone rune to its phonetic name.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Carved' : `Stone ${idx + 1}/${RUNES.length}`; },
        get over() { return over; },
        get current() { return RUNES[idx]; },
        get message() { return message; },
        guess(name) {
            if (over) return false;
            const cur = RUNES[idx];
            const ok = name === cur.name;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Carved true: ${cur.name} — ${cur.meaning}.`; }
            else { message = `${cur.sym} is ${cur.name} (${cur.meaning}).`; }
            if (idx + 1 >= RUNES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = RUNES[idx];
            const stone = document.createElement('div');
            stone.style.cssText = 'width:118px;height:132px;border-radius:26px 26px 14px 14px;border:2px solid #9ca3af;background:linear-gradient(160deg,#4b5563,#1f2937);display:grid;place-items:center;font-size:4.2rem;color:#fed7aa;box-shadow:0 12px 24px rgba(0,0,0,0.55);';
            stone.textContent = cur.sym;
            host.appendChild(stone);
            if (mode === 'a') {
                const hint = document.createElement('div');
                hint.style.cssText = 'font-size:0.84rem;color:#fed7aa;';
                hint.textContent = `Traditional gloss: ${cur.meaning}`;
                host.appendChild(hint);
            } else {
                const ogham = document.createElement('div');
                ogham.style.cssText = 'font-size:0.9rem;color:#fde68a;font-family:ui-monospace,monospace;letter-spacing:0.15em;';
                const oghamStr = ['ᚁ', 'ᚃ', 'ᚆ', 'ᚉ', 'ᚍ'][idx % 5];
                ogham.textContent = `Ogham edge: ᚛${oghamStr}᚜`;
                host.appendChild(ogham);
            }
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playTone?.(480, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'rune-stone',
    name: 'Rune Stone',
    tagline: 'Decode carved straight-stroke Elder Futhark runes etched in Nordic granite.',
    games: { a: 'Meaning Gloss', b: 'Stone Only' },
    how: [
        'Runic alphabets favored straight diagonal strokes easy to carve across wood and stone.',
        'Meaning Gloss shows the traditional poetic word beneath the stone tablet.',
        'Match all five runes to complete the runestone inscription.',
    ],
    controls: 'Click the phonetic rune name matching the carved granite glyph.',
    about: 'Inspired by c. 150 CE Elder Futhark inscriptions across Scandinavia and northern Europe.',
    create: createRuneStone,
};
