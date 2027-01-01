// Brass Astrolabe Dial (astrolabe-dial) — c. 2nd c. BCE / 10th c. Islamic brass rete (B-102).
const CASES = [
    { alt: 90, ans: 'Zenith (overhead)', options: ['Horizon', 'Low Dusk', 'High Noon', 'Zenith (overhead)'] },
    { alt: 0, ans: 'Horizon', options: ['Horizon', 'Zenith (overhead)', 'North Pole', 'Midnight'] },
    { alt: 45, ans: 'Mid-sky (45°)', options: ['Horizon', 'Low Dusk', 'Mid-sky (45°)', 'Zenith (overhead)'] },
    { alt: 15, ans: 'Low Dusk', options: ['Low Dusk', 'High Noon', 'Zenith (overhead)', 'Mid-sky (45°)'] },
];
export function createAstrolabeDial({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Sight star altitude through the brass alidade rule to read the sky.';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Sighted' : `Star ${idx + 1}/${CASES.length}`; },
        get over() { return over; }, get current() { return CASES[idx]; }, get message() { return message; },
        guess(a) {
            if (over) return false;
            const c = CASES[idx], ok = a === c.ans;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Exact bearing! ${c.alt}° = ${c.ans}.`; }
            else message = `${c.alt}° altitude corresponds to ${c.ans}.`;
            if (++idx >= CASES.length) { over = true; idx = CASES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CASES[idx];
            const rad = (-c.alt * Math.PI) / 180;
            const x2 = 70 + Math.cos(rad) * 52, y2 = 70 + Math.sin(rad) * 52;
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 140 140'); svg.setAttribute('width', '140'); svg.setAttribute('height', '140');
            svg.innerHTML = `<circle cx="70" cy="70" r="60" fill="#1e150a" stroke="#d4a64a" stroke-width="5"/>
                <line x1="16" y1="70" x2="124" y2="70" stroke="#92400e" stroke-width="2" stroke-dasharray="4 3"/>
                <line x1="70" y1="70" x2="${x2.toFixed(1)}" y2="${y2.toFixed(1)}" stroke="#fde68a" stroke-width="4"/>
                <circle cx="${x2.toFixed(1)}" cy="${y2.toFixed(1)}" r="5" fill="#38bdf8"/>
                <text x="70" y="106" text-anchor="middle" font-size="13" fill="#fde68a">${mode === 'a' ? c.alt + '°' : 'Sight'}</text>`;
            host.append(svg); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of c.options) { const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = o; b.addEventListener('click', () => { playChime?.(640, 0.1); this.guess(o); redraw(); }); g.appendChild(b); }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'astrolabe-dial', name: 'Astrolabe Dial',
    tagline: 'Read star altitude angles from the brass alidade rule of a classic mariner’s astrolabe.',
    games: { a: 'Degree Scale', b: 'Sight Only' },
    how: ['0° sits level on the horizon; 90° points directly overhead to the zenith.', 'Match all four sighted star angles accurately.'],
    controls: 'Click the sky position matching the angled brass pointer.',
    about: 'Inspired by classical Greek and medieval Islamic brass planispheric astrolabes.',
    create: createAstrolabeDial,
};
