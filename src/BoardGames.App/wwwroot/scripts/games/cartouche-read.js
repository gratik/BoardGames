// Cartouche Reader (cartouche-read) — 1822 Champollion Egyptian phonetic hieroglyph decipherment (B-069).
const SIGNS = [
    { symbol: '𓇳', name: 'Sun (Ra)', sound: 'rꜥ', options: ['Sun (Ra)', 'Water (n)', 'House (pr)', 'Bird (a)'] },
    { symbol: '𓈖', name: 'Water (n)', sound: 'n', options: ['Sun (Ra)', 'Water (n)', 'Mouth (r)', 'Reed (i)'] },
    { symbol: '𓉐', name: 'House (pr)', sound: 'pr', options: ['House (pr)', 'Sky (pt)', 'Life (ankh)', 'Reed (i)'] },
    { symbol: '𓂋', name: 'Mouth (r)', sound: 'r', options: ['Water (n)', 'Mouth (r)', 'Eye (ir)', 'Sun (Ra)'] },
    { symbol: '𓋹', name: 'Life (ankh)', sound: 'ꜥnḫ', options: ['House (pr)', 'Life (ankh)', 'Sky (pt)', 'Eye (ir)'] },
    { symbol: '𓇯', name: 'Sky (pt)', sound: 'pt', options: ['Eye (ir)', 'Sky (pt)', 'Water (n)', 'Sun (Ra)'] },
];

export function createCartoucheRead({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Read the carved Egyptian hieroglyph inside the royal oval cartouche.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Read' : `Glyph ${idx + 1}/${SIGNS.length}`; },
        get over() { return over; },
        get current() { return SIGNS[idx]; },
        get message() { return message; },
        guess(name) {
            if (over) return false;
            const cur = SIGNS[idx];
            const ok = name === cur.name;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Exact reading! ${cur.symbol} means ${cur.name}.`; }
            else { message = `${cur.symbol} represents ${cur.name} (sound: ${cur.sound}).`; }
            if (idx + 1 >= SIGNS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = SIGNS[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 220 110');
            svg.setAttribute('width', '220'); svg.setAttribute('height', '110');
            svg.innerHTML = `
                <rect x="20" y="14" width="170" height="82" rx="41" fill="#efe3c2" stroke="#92400e" stroke-width="5"/>
                <rect x="28" y="22" width="154" height="66" rx="33" fill="none" stroke="#b45309" stroke-width="2" stroke-dasharray="6 4"/>
                <line x1="196" y1="14" x2="196" y2="96" stroke="#92400e" stroke-width="6"/>
                <text x="105" y="56" text-anchor="middle" dominant-baseline="central" font-size="56" fill="#3f2408">${cur.symbol}</text>`;
            const clue = document.createElement('div');
            clue.style.cssText = 'font-size:0.82rem;color:#cbd5e1;text-align:center;';
            clue.textContent = mode === 'a' ? `Phonetic value: /${cur.sound}/` : 'Identify the carved symbol meaning';
            host.append(svg, clue);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playTone?.(540, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'cartouche-read',
    name: 'Cartouche Reader',
    tagline: 'Read phonetic Egyptian hieroglyphs framed inside carved sandstone royal cartouches.',
    games: { a: 'Phonetic Hint', b: 'Stone Only' },
    how: [
        'Each oval cartouche frames one iconic carved sign used in monumental inscriptions.',
        'Phonetic Hint displays the transliterated sound; Stone Only relies strictly on shape.',
        'Read all six signs to complete the sandstone stela.',
    ],
    controls: 'Click the meaning matching the carved hieroglyph inside the cartouche.',
    about: 'Inspired by Jean-François Champollion’s 1822 decipherment of Egyptian hieroglyphs via royal cartouches.',
    create: createCartoucheRead,
};
