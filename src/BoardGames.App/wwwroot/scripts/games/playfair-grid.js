// Playfair Digraph Grid (playfair-grid) — 1854 Charles Wheatstone 5×5 cipher (B-076).
const CASES = [
    { pair: 'TH', rule: 'Same row: shift right', answer: 'UO', options: ['UO', 'HF', 'AR', 'SC'] },
    { pair: 'BO', rule: 'Same column: shift down', answer: 'GU', options: ['GU', 'OB', 'AM', 'LK'] },
    { pair: 'AR', rule: 'Rectangle: swap columns', answer: 'BM', options: ['BM', 'RA', 'EX', 'ST'] },
    { pair: 'HI', rule: 'Rectangle: swap columns', answer: 'BM', options: ['CK', 'BM', 'IH', 'NQ'] },
    { pair: 'ME', rule: 'Same row: shift right', answer: 'NA', options: ['NA', 'EM', 'DF', 'OY'] },
];

export function createPlayfairGrid({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Apply Charles Wheatstone’s 1854 Playfair row, column, and rectangle digraph rules.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Encoded' : `Pair ${idx + 1}/${CASES.length}`; },
        get over() { return over; },
        get current() { return CASES[idx]; },
        get message() { return message; },
        guess(ans) {
            if (over) return false;
            const cur = CASES[idx];
            const ok = ans === cur.answer;
            if (ok) { score += mode === 'b' ? 180 : 120; message = `Exact digraph! ${cur.pair} → ${cur.answer}.`; }
            else { message = `${cur.pair} (${cur.rule}) encodes to ${cur.answer}.`; }
            if (idx + 1 >= CASES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = CASES[idx];
            const sq = document.createElement('div');
            sq.style.cssText = 'padding:0.65rem 1rem;border-radius:10px;background:#261b14;border:2px solid #d4a64a;font:700 1.4rem ui-monospace,monospace;color:#fde68a;text-align:center;';
            sq.textContent = `DIGRAPH: ${cur.pair}`;
            const rule = document.createElement('div');
            rule.style.cssText = 'font-size:0.8rem;color:#fed7aa;text-align:center;';
            rule.textContent = mode === 'a' ? `Rule: ${cur.rule}` : 'Key square: MONARCHY... (5×5, I/J merged)';
            host.append(sq, rule);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playTone?.(560, 0.08); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'playfair-grid',
    name: 'Playfair Grid',
    tagline: 'Encode letter pairs using Charles Wheatstone’s 1854 5×5 Playfair cipher rules.',
    games: { a: 'Rule Hint', b: 'Cipher Desk' },
    how: [
        'Playfair encrypts two-letter pairs instead of single letters to foil frequency analysis.',
        'Same row shifts right, same column shifts down, rectangles swap opposite corners.',
        'Complete all five digraph dispatches accurately.',
    ],
    controls: 'Click the encrypted two-letter digraph matching the rule.',
    about: 'Invented by Charles Wheatstone (1854) and championed by Lord Playfair.',
    create: createPlayfairGrid,
};
