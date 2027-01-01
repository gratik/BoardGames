// Axial Tilt & Seasons (equinox-tilt) — c. 200 BCE Eratosthenes & Hipparchus solstice geometry (B-084).
const CASES = [
    { name: 'June Solstice', angle: -23.4, clue: 'Northern Hemisphere tilted maximally toward the Sun' },
    { name: 'September Equinox', angle: 0.0, clue: 'Equal day and night worldwide (~12h each)' },
    { name: 'December Solstice', angle: 23.4, clue: 'Southern Hemisphere enjoys longest summer daylight' },
    { name: 'March Equinox', angle: 0.0, clue: 'Sun crosses the celestial equator heading north' },
];

const LATITUDES = [
    { id: 'london', label: 'London 51°N', lat: 51.5 },
    { id: 'equator', label: 'Equator 0°', lat: 0.0 },
    { id: 'sydney', label: 'Sydney 34°S', lat: -33.9 },
    { id: 'arctic', label: 'Arctic 66°N', lat: 66.5 },
];

export function createEquinoxTilt({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let latIdx = 0;
    let over = false;
    let message = 'Match each orbital tilt angle to its solstice or equinox.';

    function noonElevation(lat, dec) {
        return Math.max(0, Math.min(90, 90 - Math.abs(lat - dec)));
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Complete' : `Season ${idx + 1}/${CASES.length}`; },
        get over() { return over; },
        get current() { return CASES[idx]; },
        get latitude() { return LATITUDES[latIdx]; },
        setLatitude(id) {
            const found = LATITUDES.findIndex((l) => l.id === id);
            if (found >= 0) latIdx = found;
        },
        get message() { return message; },
        guess(name) {
            if (over) return false;
            const cur = CASES[idx];
            const ok = name === cur.name;
            if (ok) { score += mode === 'b' ? 180 : 120; message = `Exact tilt: ${cur.name} (${cur.angle}°).`; }
            else { message = `That axial position is ${cur.name}.`; }
            if (idx + 1 >= CASES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = CASES[idx];
            const lat = LATITUDES[latIdx];
            const dec = cur.name === 'June Solstice' ? 23.4 : cur.name === 'December Solstice' ? -23.4 : 0.0;
            const elev = noonElevation(lat.lat, dec).toFixed(1);

            const latRow = document.createElement('div');
            latRow.style.cssText = 'display:flex;gap:0.35rem;flex-wrap:wrap;justify-content:center;';
            for (const l of LATITUDES) {
                const lb = document.createElement('button');
                lb.type = 'button'; lb.className = `sk-btn${l.id === lat.id ? ' is-active' : ''}`;
                lb.style.cssText = 'font-size:0.72rem;padding:0.25rem 0.5rem;';
                lb.textContent = l.label;
                lb.setAttribute('aria-pressed', String(l.id === lat.id));
                lb.addEventListener('click', () => { this.setLatitude(l.id); redraw(); });
                latRow.appendChild(lb);
            }

            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 220 140');
            svg.setAttribute('width', '220'); svg.setAttribute('height', '140');
            svg.innerHTML = `
                <circle cx="34" cy="70" r="22" fill="#fbbf24"/>
                <g transform="translate(148 70) rotate(${cur.angle})">
                    <line x1="0" y1="-54" x2="0" y2="54" stroke="#fde68a" stroke-width="3"/>
                    <circle cx="0" cy="0" r="34" fill="#1d4ed8" stroke="#93c5fd" stroke-width="2"/>
                    <line x1="-34" y1="0" x2="34" y2="0" stroke="#fef08a" stroke-width="1.5" stroke-dasharray="4 3"/>
                </g>`;
            const clue = document.createElement('div');
            clue.style.cssText = 'font-size:0.84rem;color:#c7d2fe;text-align:center;';
            clue.textContent = mode === 'a'
                ? `${cur.clue} · Solar noon at ${lat.label}: ${elev}°`
                : `Solar declination: ${cur.angle > 0 ? '+' : ''}${cur.angle}° · Noon elev (${lat.label}): ${elev}°`;
            host.append(latRow, svg, clue);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sk-choices';
            for (const c of CASES) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sk-btn'; b.textContent = c.name;
                b.addEventListener('click', () => { playChime?.(580, 0.12); this.guess(c.name); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'equinox-tilt',
    name: 'Equinox Tilt',
    tagline: 'Match Earth’s 23.4° axial tilt to the four annual solstices and equinoxes.',
    games: { a: 'Seasonal Clue', b: 'Declination' },
    how: [
        'Observe the tilted axis line and dashed equator facing the golden Sun.',
        'Solstices peak at ±23.4° declination; equinoxes cross 0° evenly.',
        'Pick all four annual markers accurately.',
    ],
    controls: 'Click the solstice or equinox button matching the diagram.',
    about: 'Inspired by c. 200 BCE Greek astronomer Hipparchus’s measurement of the ecliptic obliquity.',
    create: createEquinoxTilt,
};
