// Antikythera Saros Wheel (saros-gear) — c. 100 BCE Greek eclipse prediction cycle (B-101).
const CASES = [
    { q: 'Length of one full Saros eclipse cycle?', ans: '18 yr 11 d', options: ['1 yr 6 d', '11 yr 0 d', '18 yr 11 d', '29 yr 5 d'] },
    { q: 'Extra hours shifting each Saros path west?', ans: '8 hours', options: ['2 hours', '8 hours', '12 hours', '24 hours'] },
    { q: 'Full Saros cycles before path returns home?', ans: '3 (54 yr)', options: ['2 (36 yr)', '3 (54 yr)', '5 (90 yr)', '7 (126 yr)'] },
    { q: 'Synodic months packed inside one Saros?', ans: '223 months', options: ['112 months', '180 months', '223 months', '365 months'] },
];
export function createSarosGear({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Decode the bronze Antikythera mechanism’s Saros eclipse gear ratios.';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Predicted' : `Gear ${idx + 1}/${CASES.length}`; },
        get over() { return over; }, get current() { return CASES[idx]; }, get message() { return message; },
        guess(a) {
            if (over) return false;
            const c = CASES[idx], ok = a === c.ans;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Exact gear ratio! ${c.ans}.`; }
            else message = `Correct Saros value: ${c.ans}.`;
            if (++idx >= CASES.length) { over = true; idx = CASES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CASES[idx];
            const dial = document.createElement('div');
            dial.style.cssText = 'width:110px;height:110px;border-radius:50%;border:6px dashed #d4a64a;background:#1e160c;display:grid;place-items:center;color:#fde68a;font:700 0.85rem ui-monospace,monospace;text-align:center;';
            dial.textContent = mode === 'a' ? 'SAROS\n223' : 'GEAR\n?';
            const q = document.createElement('div'); q.style.cssText = 'text-align:center;color:#fde68a;font-size:1rem;'; q.textContent = c.q;
            host.append(dial, q); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of c.options) { const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = o; b.addEventListener('click', () => { playChime?.(580, 0.1); this.guess(o); redraw(); }); g.appendChild(b); }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'saros-gear', name: 'Saros Gear',
    tagline: 'Predict repeating solar and lunar eclipses using the 18-year Antikythera Saros wheel.',
    games: { a: 'Dial Stamp', b: 'Astronomer' },
    how: ['The 18y 11d 8h Saros cycle aligns Moon phases, nodes, and apogee together.', 'Answer all four eclipse-cycle gear ratios accurately.'],
    controls: 'Click the value matching each Antikythera Saros gear prompt.',
    about: 'Inspired by the c. 100 BCE Greek bronze Antikythera mechanism eclipse predictor.',
    create: createSarosGear,
};
