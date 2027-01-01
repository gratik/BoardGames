// Exoplanet Transit Light-Curve (transit-dip) — 1999 HD 209458 b / Kepler photometer (B-108).
const CURVES = [
    { name: 'Flat Baseline', dip: false, depth: 0, desc: 'Steady 100.0% starlight — no crossing planet' },
    { name: 'Gas Giant Transit', dip: true, depth: 18, desc: 'Deep U-shaped 1.8% flux drop across star face' },
    { name: 'Super-Earth Dip', dip: true, depth: 8, desc: 'Subtle crisp flat-bottom dip in brightness' },
    { name: 'Unblocked Star', dip: false, depth: 0, desc: 'Normal quiet photometer curve' },
];
export function createTransitDip({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Watch each star brightness curve to spot an orbiting exoplanet transit dip!';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Surveyed' : `Curve ${idx + 1}/${CURVES.length}`; },
        get over() { return over; }, get current() { return CURVES[idx]; }, get message() { return message; },
        guess(isTransit) {
            if (over) return false;
            const c = CURVES[idx], ok = Boolean(isTransit) === c.dip;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Confirmed! ${c.name}.`; }
            else message = `That curve was ${c.name}.`;
            if (++idx >= CURVES.length) { over = true; idx = CURVES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CURVES[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 240 88'); svg.setAttribute('width', '240'); svg.setAttribute('height', '88');
            const yDip = 26 + c.depth;
            svg.innerHTML = `<rect width="240" height="88" rx="8" fill="#060a1c"/>
                <polyline points="12,26 78,26 92,${yDip} 148,${yDip} 162,26 228,26" fill="none" stroke="#4ade80" stroke-width="3"/>
                <text x="120" y="76" text-anchor="middle" font-size="10" fill="#c7d2fe">${mode === 'a' ? c.desc : 'Brightness vs. Time'}</text>`;
            host.append(svg); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const [label, val] of [['🪐 Exoplanet Transit', true], ['✨ Steady Star (No Dip)', false]]) {
                const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = label;
                b.addEventListener('click', () => { playChime?.(val ? 720 : 480, 0.1); this.guess(val); redraw(); }); g.appendChild(b);
            }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'transit-dip', name: 'Transit Dip',
    tagline: 'Detect orbiting exoplanets by spotting U-shaped dips in starlight photometer curves.',
    games: { a: 'Curve Notes', b: 'Kepler Blind' },
    how: ['When a planet passes directly in front of its star, measured starlight briefly dips.', 'Classify all four light curves to complete the exoplanet survey.'],
    controls: 'Choose Exoplanet Transit or Steady Star matching the green light curve.',
    about: 'Inspired by the Kepler space telescope transit photometry method (2009).',
    create: createTransitDip,
};
