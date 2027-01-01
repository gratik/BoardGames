// Voyager Pulsar Map (pulsar-map) — 1977 Carl Sagan / Frank Drake Golden Record diagram (B-107).
const CASES = [
    { q: 'What unit measures tick marks along each pulsar ray?', ans: '21-cm H line', options: ['1 metre', '21-cm H line', '1 AU', '100 km'] },
    { q: 'How many pulsars triangulate our Sun on the map?', ans: '14 pulsars', options: ['4 pulsars', '8 pulsars', '14 pulsars', '24 pulsars'] },
    { q: 'Longest horizontal line extending to the right points to?', ans: 'Galactic Center', options: ['Mars', 'Polaris', 'Galactic Center', 'Sirius'] },
    { q: 'Why encode distances using pulsar spin periods?', ans: 'Periods slow predictably', options: ['They never emit radio', 'Periods slow predictably', 'They orbit Earth', 'Color changes yearly'] },
];
export function createPulsarMap({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Decode the 1977 Voyager Golden Record interstellar pulsar map.';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Decoded' : `Ray ${idx + 1}/${CASES.length}`; },
        get over() { return over; }, get current() { return CASES[idx]; }, get message() { return message; },
        guess(a) {
            if (over) return false;
            const c = CASES[idx], ok = a === c.ans;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Exact reading! ${c.ans}.`; }
            else message = `Correct Voyager map key: ${c.ans}.`;
            if (++idx >= CASES.length) { over = true; idx = CASES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CASES[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 140 90'); svg.setAttribute('width', '160'); svg.setAttribute('height', '102');
            let lines = '<rect width="140" height="90" rx="8" fill="#060a1c"/>';
            for (let i = 0; i < 14; i++) {
                const a = (i / 14) * Math.PI * 2, len = i === 0 ? 64 : 26 + ((i * 13) % 24);
                lines += `<line x1="56" y1="45" x2="${(56 + Math.cos(a) * len).toFixed(1)}" y2="${(45 + Math.sin(a) * len).toFixed(1)}" stroke="#d4a64a" stroke-width="1.3" stroke-dasharray="4 2"/>`;
            }
            lines += '<circle cx="56" cy="45" r="3.5" fill="#fef08a"/>';
            svg.innerHTML = lines;
            const q = document.createElement('div'); q.style.cssText = 'text-align:center;color:#fde68a;font-size:0.95rem;'; q.textContent = c.q;
            host.append(svg, q); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of c.options) { const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = o; b.addEventListener('click', () => { playChime?.(680, 0.1); this.guess(o); redraw(); }); g.appendChild(b); }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'pulsar-map', name: 'Pulsar Map',
    tagline: 'Decode the 1977 Voyager Golden Record 14-pulsar galactic triangulation diagram.',
    games: { a: 'Standard', b: 'Deep Space' },
    how: ['Fourteen radial dashed rays mark pulsar directions and binary spin frequencies.', 'The 21-cm hydrogen hyperfine wavelength acts as a universal ruler.'],
    controls: 'Click the answer matching the Voyager Golden Record key.',
    about: 'Honors Frank Drake and Carl Sagan’s 1972/1977 Pioneer & Voyager pulsar star map.',
    create: createPulsarMap,
};
