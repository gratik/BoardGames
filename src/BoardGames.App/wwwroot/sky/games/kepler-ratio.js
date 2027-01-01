// Kepler Ratio Lab (kepler-ratio) — 1619 Johannes Kepler Third Law P^2 = a^3 (B-099).
const CASES = [
    { name: 'Earth (1 AU)', au: 1, answer: 1.0, options: [0.5, 1.0, 2.0, 4.0] },
    { name: '4 AU World', au: 4, answer: 8.0, options: [4.0, 6.0, 8.0, 16.0] },
    { name: '9 AU Ringed', au: 9, answer: 27.0, options: [9.0, 18.0, 27.0, 81.0] },
    { name: 'Mars (~1.5 AU)', au: 1.52, answer: 1.88, options: [1.2, 1.88, 3.0, 4.5] },
    { name: 'Jupiter (~5.2 AU)', au: 5.2, answer: 11.86, options: [5.2, 8.4, 11.86, 27.0] },
];

export function createKeplerRatio({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Apply Kepler’s Third Law (P² = a³) to estimate each orbital period in Earth years.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Solved' : `Orbit ${idx + 1}/${CASES.length}`; },
        get over() { return over; },
        get current() { return CASES[idx]; },
        get message() { return message; },
        guess(years) {
            if (over) return false;
            const cur = CASES[idx];
            const ok = Math.abs(Number(years) - cur.answer) < 0.05;
            if (ok) { score += mode === 'b' ? 200 : 140; message = `Exact! At ${cur.au} AU, orbital period P = ${cur.answer} yr.`; }
            else { message = `√(${cur.au}³) ≈ ${cur.answer} Earth years.`; }
            if (idx + 1 >= CASES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = CASES[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 240 110');
            svg.setAttribute('width', '240'); svg.setAttribute('height', '110');
            const rx = Math.min(104, 24 + cur.au * 9);
            const ry = Math.round(rx * 0.44);
            svg.innerHTML = `
                <rect width="240" height="110" rx="10" fill="#060a1c"/>
                <ellipse cx="120" cy="55" rx="${rx}" ry="${ry}" fill="none" stroke="#818cf8" stroke-width="2" stroke-dasharray="5 3"/>
                <circle cx="120" cy="55" r="11" fill="#fbbf24"/>
                <circle cx="${120 + rx}" cy="55" r="6" fill="#38bdf8"/>
                <line x1="120" y1="55" x2="${120 + rx}" y2="55" stroke="#fde68a" stroke-width="1.5"/>
                <text x="120" y="${Math.min(102, 55 + ry + 18)}" text-anchor="middle" font-size="11" fill="#fde68a">a = ${cur.au} AU</text>`;
            const eq = document.createElement('div');
            eq.style.cssText = 'text-align:center;font-family:Georgia,serif;font-size:1.1rem;color:#fde68a;';
            eq.textContent = mode === 'a' ? `${cur.name} · P = √(a³)` : `${cur.au} AU · Orbital Period (yr)?`;
            host.append(svg, eq);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sk-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sk-btn'; b.textContent = `${opt} yr`;
                b.addEventListener('click', () => { playChime?.(580, 0.12); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'kepler-ratio',
    name: 'Kepler’s Law',
    tagline: 'Calculate planetary orbital periods from semi-major axis distance using P² = a³.',
    games: { a: 'Formula Hint', b: 'Astronomer' },
    how: [
        'Kepler’s 1619 Third Law relates orbital period P (years) to distance a (AU): P² = a³.',
        'For example, at 4 AU: 4³ = 64, and √64 = 8 Earth years.',
        'Solve all five orbits to verify your observatory tables.',
    ],
    controls: 'Click the orbital period in Earth years matching distance a.',
    about: 'Inspired by Johannes Kepler’s 1619 Harmonices Mundi discovery of planetary harmonic law.',
    create: createKeplerRatio,
};
