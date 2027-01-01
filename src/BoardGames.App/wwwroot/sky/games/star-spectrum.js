// Spectral Star Classes (star-spectrum) — 1901 Annie Jump Cannon O-B-A-F-G-K-M (B-103).
const STARS = [
    { cls: 'O / B', color: '#60a5fa', temp: '20,000–40,000 K', options: ['O / B', 'A', 'G', 'M'] },
    { cls: 'A', color: '#f8fafc', temp: '7,500–10,000 K', options: ['O / B', 'A', 'K', 'M'] },
    { cls: 'G', color: '#fde047', temp: '5,200–6,000 K (Sun)', options: ['B', 'F', 'G', 'M'] },
    { cls: 'K', color: '#fb923c', temp: '3,700–5,200 K', options: ['A', 'G', 'K', 'M'] },
    { cls: 'M', color: '#ef4444', temp: '2,400–3,700 K', options: ['O / B', 'A', 'G', 'M'] },
];
export function createStarSpectrum({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Classify stars along Annie Jump Cannon’s O-B-A-F-G-K-M temperature scale.';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Logged' : `Star ${idx + 1}/${STARS.length}`; },
        get over() { return over; }, get current() { return STARS[idx]; }, get message() { return message; },
        guess(cls) {
            if (over) return false;
            const c = STARS[idx], ok = cls === c.cls;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Exact spectral class ${c.cls} (${c.temp}).`; }
            else message = `Class ${c.cls} shines at ${c.temp}.`;
            if (++idx >= STARS.length) { over = true; idx = STARS.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = STARS[idx];
            const orb = document.createElement('div');
            orb.style.cssText = `width:84px;height:84px;border-radius:50%;background:${c.color};box-shadow:0 0 30px ${c.color};margin:0.5rem auto;`;
            const sub = document.createElement('div'); sub.style.cssText = 'text-align:center;color:#c7d2fe;font-size:0.86rem;';
            sub.textContent = mode === 'a' ? `Surface temp: ${c.temp}` : 'Hottest Blue → Coolest Red (O B A F G K M)';
            host.append(orb, sub); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of c.options) { const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = `Class ${o}`; b.addEventListener('click', () => { playChime?.(700, 0.1); this.guess(o); redraw(); }); g.appendChild(b); }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'star-spectrum', name: 'Star Spectrum',
    tagline: 'Match glowing blue, yellow, orange, and red stars to the O-B-A-F-G-K-M spectral scale.',
    games: { a: 'Kelvin Temp', b: 'Colour Only' },
    how: ['Blue O/B stars burn hottest above 20,000 K; red M dwarfs glow coolest near 3,000 K.', 'Our own Sun is a yellow Class G star near 5,800 K.'],
    controls: 'Click the spectral letter class matching the glowing star.',
    about: 'Honors Annie Jump Cannon’s 1901 Harvard stellar classification system.',
    create: createStarSpectrum,
};
