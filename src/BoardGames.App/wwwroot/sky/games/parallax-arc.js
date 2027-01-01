// Stellar Parallax (parallax-arc) — 1838 Friedrich Bessel d = 1 / p parsecs (B-105).
const CASES = [
    { p: 1.0, d: 1, options: [1, 2, 5, 10] },
    { p: 0.5, d: 2, options: [0.5, 2, 4, 5] },
    { p: 0.25, d: 4, options: [2, 4, 8, 25] },
    { p: 0.1, d: 10, options: [1, 5, 10, 100] },
    { p: 0.05, d: 20, options: [5, 10, 20, 50] },
];
export function createParallaxArc({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Compute star distance in parsecs from parallax angle using d = 1 / p.';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Measured' : `Star ${idx + 1}/${CASES.length}`; },
        get over() { return over; }, get current() { return CASES[idx]; }, get message() { return message; },
        guess(val) {
            if (over) return false;
            const c = CASES[idx], ok = Number(val) === c.d;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Exact! 1 / ${c.p}″ = ${c.d} pc.`; }
            else message = `At ${c.p}″ parallax, distance is ${c.d} parsecs.`;
            if (++idx >= CASES.length) { over = true; idx = CASES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CASES[idx];
            const t = document.createElement('div');
            t.style.cssText = 'text-align:center;color:#fde68a;font:700 1.35rem Georgia,serif;';
            t.textContent = `Parallax p = ${c.p} arcsec → ? pc`;
            const s = document.createElement('div'); s.style.cssText = 'text-align:center;color:#c7d2fe;font-size:0.82rem;';
            s.textContent = mode === 'a' ? 'Formula: distance (pc) = 1 ÷ p (arcseconds)' : 'First measured by Bessel (1838)';
            host.append(t, s); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of c.options) { const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = `${o} pc`; b.addEventListener('click', () => { playChime?.(620, 0.1); this.guess(o); redraw(); }); g.appendChild(b); }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'parallax-arc', name: 'Parallax Arc',
    tagline: 'Measure star distances in parsecs from tiny parallax angles (d = 1 / p).',
    games: { a: 'Formula Hint', b: 'Observer' },
    how: ['A star with a parallax of 1 arcsecond sits exactly 1 parsec away (~3.26 light-years).', 'Smaller angles mean farther stars: d = 1 ÷ p.'],
    controls: 'Click the distance in parsecs matching angle p.',
    about: 'Inspired by Friedrich Bessel’s landmark 1838 parallax measurement of 61 Cygni.',
    create: createParallaxArc,
};
