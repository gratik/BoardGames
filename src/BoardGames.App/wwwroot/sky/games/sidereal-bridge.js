// Sundial-to-Sidereal Bridge (sidereal-bridge) — links /clocks/ and /sky/ (B-109).
const CASES = [
    { q: 'Length of one true Sidereal day (star-to-star)?', ans: '23h 56m 4s', options: ['23h 56m 4s', '24h 00m 0s', '24h 04m 0s', '24h 50m 0s'] },
    { q: 'How much earlier do stars rise every night?', ans: '4 min earlier', options: ['4 min earlier', '4 min later', '30 min earlier', '1 hr later'] },
    { q: 'Length of a mean Solar day (noon-to-noon)?', ans: '24h 00m 0s', options: ['23h 56m 4s', '24h 00m 0s', '24h 04m 0s', '12h 00m 0s'] },
    { q: 'Why is the Solar day ~4 min longer than Sidereal?', ans: 'Earth orbits the Sun', options: ['Moon drags tides', 'Earth orbits the Sun', 'Air refracts noon', 'Leap seconds'] },
];
export function createSiderealBridge({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Bridge solar sundial time (/clocks/) to star-fixed sidereal time (/sky/)!';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Synced' : `Tick ${idx + 1}/${CASES.length}`; },
        get over() { return over; }, get current() { return CASES[idx]; }, get message() { return message; },
        guess(a) {
            if (over) return false;
            const c = CASES[idx], ok = a === c.ans;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Exact clock bridge! ${c.ans}.`; }
            else message = `Correct answer: ${c.ans}.`;
            if (++idx >= CASES.length) { over = true; idx = CASES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CASES[idx];
            const bridge = document.createElement('div');
            bridge.style.cssText = 'display:flex;gap:0.6rem;justify-content:center;font:700 0.85rem ui-monospace,monospace;color:#fde68a;';
            bridge.textContent = '☀ Solar 24h00m  ⇄  ★ Sidereal 23h56m';
            const q = document.createElement('div'); q.style.cssText = 'text-align:center;color:#fde68a;font-size:1.05rem;'; q.textContent = c.q;
            host.append(bridge, q); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of c.options) { const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = o; b.addEventListener('click', () => { playChime?.(600, 0.1); this.guess(o); redraw(); }); g.appendChild(b); }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'sidereal-bridge', name: 'Sidereal Bridge',
    tagline: 'Convert between mean solar sundial time (24h 00m) and star-fixed sidereal time (23h 56m).',
    games: { a: 'Dial Comparison', b: 'Observatory' },
    how: ['Earth spins 360° in 23h 56m 4s (sidereal day), then turns ~1° farther to face the Sun again.', 'Answer all four questions linking our /clocks/ and /sky/ shelves.'],
    controls: 'Click the correct sidereal or solar clock conversion.',
    about: 'Links vintage solar horology (/clocks/) with modern observatory sidereal tracking (/sky/).',
    create: createSiderealBridge,
};
