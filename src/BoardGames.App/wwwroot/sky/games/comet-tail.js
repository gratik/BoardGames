// Comet Solar Wind Tail (comet-tail) — 1951 Ludwig Biermann solar wind direction (B-106).
const CASES = [
    { sun: 'LEFT', ans: 'RIGHT', clue: 'Sun shines from left edge' },
    { sun: 'RIGHT', ans: 'LEFT', clue: 'Sun shines from right edge' },
    { sun: 'TOP', ans: 'BOTTOM', clue: 'Sun shines from above' },
    { sun: 'BOTTOM', ans: 'TOP', clue: 'Sun shines from below' },
];
export function createCometTail({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Remember: a comet’s glowing ion tail ALWAYS points directly away from the Sun!';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Logged' : `Pass ${idx + 1}/${CASES.length}`; },
        get over() { return over; }, get current() { return CASES[idx]; }, get message() { return message; },
        guess(dir) {
            if (over) return false;
            const c = CASES[idx], ok = dir === c.ans;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Correct! Solar wind pushes the tail ${c.ans}.`; }
            else message = `With Sun at ${c.sun}, the ion tail sweeps ${c.ans}.`;
            if (++idx >= CASES.length) { over = true; idx = CASES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CASES[idx];
            const pos = { LEFT: [26, 55], RIGHT: [194, 55], TOP: [110, 18], BOTTOM: [110, 92] }[c.sun];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 220 110'); svg.setAttribute('width', '220'); svg.setAttribute('height', '110');
            svg.innerHTML = `<rect width="220" height="110" rx="10" fill="#060a1c"/>
                <circle cx="${pos[0]}" cy="${pos[1]}" r="14" fill="#fbbf24"/>
                <circle cx="110" cy="55" r="8" fill="#bae6fd"/>
                <text x="110" y="102" text-anchor="middle" font-size="10" fill="#c7d2fe">${mode === 'a' ? c.clue : 'Which way does the tail point?'}</text>`;
            host.append(svg); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of ['LEFT', 'RIGHT', 'TOP', 'BOTTOM']) { const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = `Tail ${o}`; b.addEventListener('click', () => { playChime?.(660, 0.1); this.guess(o); redraw(); }); g.appendChild(b); }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'comet-tail', name: 'Comet Tail',
    tagline: 'Point the glowing comet ion tail directly away from the blowing solar wind.',
    games: { a: 'Solar Hint', b: 'Space Quiz' },
    how: ['Even as a comet moves away from the Sun, its ion tail leads ahead of it, pushed by solar wind.', 'Pick the direction directly opposite the golden Sun.'],
    controls: 'Click the direction opposite the Sun position.',
    about: 'Inspired by Ludwig Biermann’s 1951 discovery of the solar wind driving comet ion tails.',
    create: createCometTail,
};
