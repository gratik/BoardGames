// Lunar Phase Dial (moon-phase) — c. 500 BCE Babylonian synodic month cycle (B-083).
const PHASES = [
    { name: 'New Moon', sym: '●', lit: 0, desc: '0% illuminated — dark disk between Earth and Sun' },
    { name: 'First Quarter', sym: '◐', lit: 50, desc: 'Right half illuminated — 7 days after New Moon' },
    { name: 'Full Moon', sym: '○', lit: 100, desc: '100% illuminated — opposite the Sun' },
    { name: 'Last Quarter', sym: '◑', lit: 50, desc: 'Left half illuminated — waning back toward New' },
    { name: 'Waxing Crescent', sym: '🌒', lit: 22, desc: 'Thin glowing sliver growing brighter nightly' },
];

export function createMoonPhase({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let south = false;
    let over = false;
    let message = 'Identify each classic lunar phase around the 29.5-day synodic cycle.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Logged' : `Night ${idx + 1}/${PHASES.length}`; },
        get over() { return over; },
        get current() { return PHASES[idx]; },
        get hemisphere() { return south ? 'south' : 'north'; },
        toggleHemisphere() { south = !south; },
        get message() { return message; },
        guess(name) {
            if (over) return false;
            const cur = PHASES[idx];
            const ok = name === cur.name;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Exact phase: ${cur.name}!`; }
            else { message = `That disk shows ${cur.name}.`; }
            if (idx + 1 >= PHASES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = PHASES[idx];
            const hemiBtn = document.createElement('button');
            hemiBtn.type = 'button'; hemiBtn.className = 'sk-btn';
            hemiBtn.style.cssText = 'font-size:0.74rem;padding:0.2rem 0.6rem;margin-bottom:0.25rem;';
            hemiBtn.textContent = south ? '🌍 Southern Sky (flipped)' : '🌍 Northern Sky';
            hemiBtn.addEventListener('click', () => { this.toggleHemisphere(); redraw(); });
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 120 120');
            svg.setAttribute('width', '128'); svg.setAttribute('height', '128');
            let inner = '';
            if (cur.name === 'Full Moon') inner = '<circle cx="60" cy="60" r="46" fill="url(#moonGlow)"/>';
            else if (cur.name === 'First Quarter') inner = '<path d="M60,14 A46,46 0 0,1 60,106 Z" fill="url(#moonGlow)"/>';
            else if (cur.name === 'Last Quarter') inner = '<path d="M60,14 A46,46 0 0,0 60,106 Z" fill="url(#moonGlow)"/>';
            else if (cur.name === 'Waxing Crescent') inner = '<path d="M60,14 A46,46 0 0,1 60,106 A26,46 0 0,0 60,14 Z" fill="url(#moonGlow)"/>';
            const flip = south ? ' transform="translate(120 0) scale(-1 1)"' : '';
            svg.innerHTML = `<defs><radialGradient id="moonGlow" cx="42%" cy="38%" r="60%"><stop offset="0%" stop-color="#fffbeb"/><stop offset="100%" stop-color="#d6d3d1"/></radialGradient></defs><g${flip}><circle cx="60" cy="60" r="48" fill="#0f172a" stroke="#818cf8" stroke-width="2.5"/>${inner}</g>`;
            host.append(hemiBtn, svg);
            if (mode === 'a') {
                const desc = document.createElement('div');
                desc.style.cssText = 'font-size:0.82rem;color:#c7d2fe;text-align:center;';
                desc.textContent = cur.desc;
                host.appendChild(desc);
            }
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sk-choices';
            const opts = ['New Moon', 'First Quarter', 'Full Moon', 'Last Quarter'];
            if (!opts.includes(cur.name)) opts[0] = cur.name;
            for (const opt of opts) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sk-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playChime?.(660, 0.12); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'moon-phase',
    name: 'Lunar Phase Dial',
    tagline: 'Name waxing, full, quarter, and crescent phases across the 29.5-day lunar month.',
    games: { a: 'Almanac Clue', b: 'Sky Only' },
    how: [
        'Observe which portion of the lunar disc catches direct sunlight.',
        'In the Northern Hemisphere, light builds from right to left while waxing.',
        'Match all five moon phases to finish your almanac entry.',
    ],
    controls: 'Click the lunar phase button matching the illuminated disk.',
    about: 'Inspired by c. 500 BCE Babylonian astronomical lunar calendars.',
    create: createMoonPhase,
};
