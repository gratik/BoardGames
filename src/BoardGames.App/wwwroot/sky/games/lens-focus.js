// Telescope Optics Lab (lens-focus) — 1608–1611 refractor magnification & inversion (B-100).
const CASES = [
    { name: '20× Spyglass', objMm: 600, eyeMm: 30, mag: 20, inverted: true, options: ['10×', '20×', '30×', '60×'] },
    { name: '50× Lunar Tube', objMm: 1000, eyeMm: 20, mag: 50, inverted: true, options: ['20×', '40×', '50×', '100×'] },
    { name: '100× Planetary', objMm: 1200, eyeMm: 12, mag: 100, inverted: true, options: ['50×', '80×', '100×', '120×'] },
    { name: '40× Field Scope', objMm: 800, eyeMm: 20, mag: 40, inverted: true, options: ['20×', '32×', '40×', '80×'] },
    { name: '25× Star Sweeper', objMm: 500, eyeMm: 20, mag: 25, inverted: true, options: ['15×', '25×', '35×', '50×'] },
];

export function createLensFocus({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Compute refracting telescope magnification using M = f_obj / f_eye.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Focused' : `Tube ${idx + 1}/${CASES.length}`; },
        get over() { return over; },
        get current() { return CASES[idx]; },
        get message() { return message; },
        guess(label) {
            if (over) return false;
            const cur = CASES[idx];
            const ok = label === `${cur.mag}×`;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Sharp focus! ${cur.objMm}mm / ${cur.eyeMm}mm = ${cur.mag}×.`; }
            else { message = `${cur.objMm} / ${cur.eyeMm} = ${cur.mag}× magnification.`; }
            if (idx + 1 >= CASES.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = CASES[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 260 96');
            svg.setAttribute('width', '260'); svg.setAttribute('height', '96');
            svg.innerHTML = `
                <rect width="260" height="96" rx="10" fill="#060a1c"/>
                <rect x="26" y="28" width="184" height="40" rx="6" fill="#3b2614" stroke="#d4a64a" stroke-width="2.5"/>
                <ellipse cx="28" cy="48" rx="6" ry="20" fill="#93c5fd" opacity="0.8"/>
                <ellipse cx="210" cy="48" rx="5" ry="14" fill="#bae6fd" opacity="0.9"/>
                <line x1="28" y1="32" x2="176" y2="48" stroke="#fde68a" stroke-width="1.4"/>
                <line x1="28" y1="64" x2="176" y2="48" stroke="#fde68a" stroke-width="1.4"/>
                <line x1="176" y1="48" x2="210" y2="40" stroke="#38bdf8" stroke-width="1.4"/>
                <line x1="176" y1="48" x2="210" y2="56" stroke="#38bdf8" stroke-width="1.4"/>
                <text x="118" y="84" text-anchor="middle" font-size="11" fill="#fde68a">f_obj = ${cur.objMm}mm  ·  f_eye = ${cur.eyeMm}mm</text>`;
            const note = document.createElement('div');
            note.style.cssText = 'font-size:0.82rem;color:#c7d2fe;text-align:center;';
            note.textContent = mode === 'a' ? `M = f_obj ÷ f_eye (Keplerian image inverted)` : `${cur.name} — magnification?`;
            host.append(svg, note);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sk-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sk-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playChime?.(620, 0.12); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'lens-focus',
    name: 'Lens & Focus',
    tagline: 'Compute refracting telescope magnification from objective and eyepiece focal lengths.',
    games: { a: 'Formula Hint', b: 'Optician' },
    how: [
        'Divide the objective lens focal length (f_obj) by the eyepiece focal length (f_eye).',
        'A Keplerian twin-convex refractor inverts the image upside down for wider field of view.',
        'Tune all five brass refractor tubes accurately.',
    ],
    controls: 'Click the magnification matching the ray-diagram telescope tube.',
    about: 'Inspired by Hans Lippershey (1608), Galileo Galilei (1609), and Johannes Kepler’s 1611 refracting optics.',
    create: createLensFocus,
};
