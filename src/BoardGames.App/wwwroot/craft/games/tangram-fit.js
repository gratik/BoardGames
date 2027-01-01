// Tangram Silhouette (tangram-fit) — c. 1796 Qing dynasty seven-piece dissection (#312).
const SHAPES = [
    { name: 'House', area: 'Square + Roof', poly: '40,120 110,45 180,120 180,185 40,185', hint: 'Uses both large triangles as the base square and medium triangle on the gable.' },
    { name: 'Sailboat', area: 'Hull + Mast', poly: '35,145 185,145 155,180 65,180 110,145 110,40 165,130 110,130', hint: 'Two large triangles form the billowing sail over the parallelogram hull.' },
    { name: 'Fox', area: 'Seated Silhouette', poly: '50,185 75,90 60,40 95,65 125,40 115,90 165,120 155,185', hint: 'Small triangles become the pointed ears perched above the tilted square head.' },
    { name: 'Candle', area: 'Base + Flame', poly: '90,185 130,185 130,105 90,105 110,35 128,78 92,78', hint: 'The parallelogram tilts upright as the flame hovering above the small square wick.' },
];

export function createTangramFit({ mode = 'a' } = {}) {
    const pieces = [
        { id: 'LT1', name: 'Large △ A', color: '#f59e0b', rot: 0, placed: false },
        { id: 'LT2', name: 'Large △ B', color: '#ef4444', rot: 0, placed: false },
        { id: 'MT', name: 'Medium △', color: '#14b8a6', rot: 0, placed: false },
        { id: 'SQ', name: 'Square □', color: '#3b82f6', rot: 0, placed: false },
        { id: 'PG', name: 'Parallelogram ▱', color: '#a855f7', rot: 0, placed: false },
        { id: 'ST1', name: 'Small △ A', color: '#22c55e', rot: 0, placed: false },
        { id: 'ST2', name: 'Small △ B', color: '#ec4899', rot: 0, placed: false },
    ];
    let shapeIdx = 0;
    let score = 0;
    let over = false;
    let message = 'Rotate and lock all 7 tan pieces to complete the classic silhouette.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Complete' : `${SHAPES[shapeIdx].name} (${shapeIdx + 1}/${SHAPES.length})`; },
        get over() { return over; },
        get pieces() { return pieces; },
        get shape() { return SHAPES[shapeIdx]; },
        get message() { return message; },
        togglePiece(id) {
            if (over) return;
            const p = pieces.find((x) => x.id === id);
            if (!p) return;
            p.rot = (p.rot + 45) % 360;
            if (mode === 'a' || p.rot % 90 === 0) p.placed = !p.placed;
            else p.placed = true;
            const doneCount = pieces.filter((x) => x.placed).length;
            score += p.placed ? 30 : 0;
            if (doneCount === pieces.length) {
                score += 120;
                if (shapeIdx + 1 >= SHAPES.length) {
                    over = true;
                    message = `All ${SHAPES.length} silhouettes solved! Final score ${score}.`;
                } else {
                    const prev = SHAPES[shapeIdx].name;
                    shapeIdx++;
                    pieces.forEach((x) => { x.placed = false; x.rot = 0; });
                    message = `${prev} complete! Next silhouette: ${SHAPES[shapeIdx].name}.`;
                }
            } else {
                message = `${p.name} rotated to ${p.rot}° — ${doneCount}/7 placed.`;
            }
        },
        mount(host, { redraw, playSnap }) {
            host.innerHTML = '';
            const s = SHAPES[shapeIdx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 220 200');
            svg.setAttribute('width', '220'); svg.setAttribute('height', '190');
            const doneCount = pieces.filter((x) => x.placed).length;
            const fill = doneCount > 0 ? `rgba(20,184,166,${(0.18 + doneCount * 0.1).toFixed(2)})` : '#0a1210';
            svg.innerHTML = `<polygon points="${s.poly}" fill="${fill}" stroke="#99f6e4" stroke-width="3" stroke-linejoin="round"/>
                <text x="110" y="196" text-anchor="middle" fill="#ccfbf1" font-family="ui-monospace,monospace" font-size="11">${s.name} · ${doneCount}/7 tans locked</text>`;
            const hint = document.createElement('div');
            hint.style.cssText = 'font-size:0.78rem;color:#99f6e4;text-align:center;max-width:380px;';
            hint.textContent = s.hint;
            const tray = document.createElement('div');
            tray.className = 'cr-row';
            for (const p of pieces) {
                const b = document.createElement('button');
                b.type = 'button';
                b.className = `cr-btn${p.placed ? ' primary' : ''}`;
                b.style.borderColor = p.color;
                b.textContent = `${p.placed ? '✓ ' : ''}${p.name} ${p.rot}°`;
                b.addEventListener('click', () => { playSnap?.(p.placed ? 440 : 660, 0.05); this.togglePiece(p.id); redraw(); });
                tray.appendChild(b);
            }
            host.append(svg, hint, tray);
        },
    };
}

export const GAME = {
    id: 'tangram-fit',
    name: 'Tangram Silhouette',
    tagline: 'Rotate and lock all seven classic tan polygons to complete traditional silhouettes.',
    games: { a: 'Snap 45°', b: '90° Strict' },
    how: [
        'Study the silhouette outline and its placement tip below the frame.',
        'Click each of the seven tan buttons to rotate and lock it into the figure.',
        'Complete all four classic silhouettes: House, Sailboat, Fox, and Candle.',
    ],
    controls: 'Click tan piece buttons to rotate and lock, or press Reset to start over.',
    about: 'Inspired by the c. 1796 Qing dynasty seven-piece Chinese dissection puzzle.',
    create: createTangramFit,
};
