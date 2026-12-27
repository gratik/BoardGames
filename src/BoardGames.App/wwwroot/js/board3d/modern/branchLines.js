// Branch Lines: Great Britain on the left, cards and tickets on the right. The cells must match BranchLinesRules, and the lines Railway.
import { startBoard, speckle, slab, plate, swapPieces, flyIn, backPattern, roundRect, text } from './kit.js';

const N = 30, OPEN = 3 * N, PACK = OPEN + 5, TICKETS = OPEN + 6, OFFER = 8 * N, CHOSEN = 9 * N + 5, PICKED = 100, W = 22, D = 15.8, MX = -5.45;
/** The towns, and where they lie on the map. */
const TOWNS = [
    ['Inverness', -2.88, 6.90], ['Aberdeen', -0.19, 6.29], ['Fort William', -4.25, 5.68], ['Perth', -1.84, 5.09], ['Glasgow', -3.24, 3.79], ['Edinburgh', -1.27, 3.89], ['Stranraer',
    -4.25, 2.22], ['Carlisle', -1.46, 2.04], ['Newcastle', 0.83, 2.31], ['Lancaster', -1.33, 0.46], ['York', 1.21, 0.55], ['Hull', 2.60, -0.09], ['Liverpool', -1.71, -1.02],
    ['Manchester', -0.32, -0.61], ['Sheffield', 1.21, -1.02], ['Holyhead', -3.87, -0.74], ['Nottingham', 1.52, -2.13], ['Norwich', 4.64, -2.04], ['Birmingham', -0.13, -2.50],
    ['Aberystwyth', -3.24, -2.50], ['Cambridge', 3.05, -3.15], ['Swansea', -3.30, -3.79], ['Cardiff', -1.91, -4.35], ['Bristol', -0.57, -4.72], ['Oxford', 1.02, -3.70], ['London',
    2.54, -4.44], ['Dover', 4.70, -5.18], ['Brighton', 2.73, -6.01], ['Southampton', 0.89, -5.74], ['Exeter', -1.84, -5.92], ['Penzance', -4.64, -7.03],
];
/** From, to, length, colour (0 is any). */
const LINES = [
    [0, 1, 4, 1], [0, 2, 2, 0], [0, 3, 3, 7], [0, 3, 3, 8], [1, 3, 3, 4], [2, 3, 3, 0], [2, 4, 3, 3], [3, 4, 3, 0], [3, 5, 2, 6], [3, 5, 2, 0], [4, 5, 3, 5], [4, 5, 3, 2], [4, 6, 3, 8], [4, 7, 3, 1], [4, 7, 3, 7], [5, 7, 3, 3],
    [5, 8, 4, 4], [5, 8, 4, 8], [1, 5, 4, 5], [6, 7, 4, 6], [7, 8, 3, 0], [7, 9, 2, 2], [7, 9, 2, 5], [8, 10, 2, 7], [8, 10, 2, 6], [9, 10, 4, 0], [10, 11, 2, 0], [9, 12, 2, 0], [9, 13, 2, 4], [10, 14, 2, 0], [10, 14, 2, 0],
    [11, 14, 2, 8], [12, 13, 2, 0], [12, 13, 2, 0], [13, 14, 2, 0], [12, 15, 3, 1], [15, 19, 3, 2], [12, 18, 3, 7], [12, 18, 3, 3], [13, 18, 3, 1], [13, 18, 3, 8], [14, 16, 1, 0], [14, 16, 1, 0], [11, 17, 4, 5], [11, 16, 3, 3],
    [16, 18, 2, 4], [16, 20, 2, 2], [17, 20, 3, 0], [18, 19, 4, 6], [18, 24, 2, 5], [18, 24, 2, 3], [18, 23, 3, 2], [19, 21, 2, 0], [21, 22, 2, 0], [21, 22, 2, 0], [22, 23, 2, 0], [22, 23, 2, 0], [22, 18, 4, 8], [23, 24, 3, 4],
    [23, 29, 2, 1], [23, 29, 2, 6], [23, 28, 2, 7], [24, 25, 2, 0], [24, 25, 2, 0], [24, 28, 3, 0], [24, 20, 3, 1], [20, 25, 2, 0], [20, 25, 2, 0], [17, 25, 4, 8], [25, 26, 3, 6], [25, 26, 3, 4], [25, 27, 2, 0], [25, 27, 2, 0],
    [25, 28, 3, 3], [25, 28, 3, 5], [27, 26, 3, 0], [28, 27, 3, 0], [28, 29, 4, 2], [29, 30, 4, 7], [29, 30, 4, 4], [21, 30, 5, 1]
];
/** In the fuller game: ferries (from, to, engines needed), which are grey, and tunnels. Railway has the same lists. */
const FERRIES = [[21, 30, 2], [1, 5, 1], [6, 7, 1], [15, 19, 1], [11, 17, 1]], TUNNELS = [[22, 23], [13, 14], [25, 27], [9, 10], [23, 24], [28, 29]];
const ferry = l => FERRIES.find(([a, b]) => a === LINES[l][0] && b === LINES[l][1])?.[2] ?? 0, tunnel = l => TUNNELS.some(([a, b]) => a === LINES[l][0] && b === LINES[l][1]);
const fuller = s => s?.variant === 1;
/** The town whose station a cell holds, or -1. */
const townAt = i => { const row = Math.floor(i / N), c = i % N; return i >= 82 && i < 90 ? i - 82 : row === 3 && c >= 13 ? c - 5 : (row === 4 || row === 5) && c >= 27 ? 25 + (row - 4) * 3 + c - 27 : -1; };
const PAIRS = [[0, 25], [1, 23], [30, 5], [2, 26], [4, 28], [15, 17], [6, 11], [8, 22], [0, 12], [1, 13], [5, 20], [7, 27], [10, 29], [21, 26], [12, 25], [30, 18], [9, 24], [4, 14], [3, 15], [19, 25], [11, 28], [17, 23], [2, 8], [13, 27], [29, 20], [6, 1], [19, 16], [22, 10], [5, 18], [30, 25]];
const HEX = ['#8d8a83', '#c8372d', '#e07a1f', '#e8c62c', '#3a9a4b', '#2f6fc4', '#8a4fb0', '#33343a', '#f0ede4'], NAMES = ['Engine', 'red', 'orange', 'yellow', 'green', 'blue', 'purple', 'black', 'white'];
/** A mark for each colour, so that nobody needs to tell the colours apart. */
const SIGN = ['✹', '●', '▲', '■', '◆', '★', '✚', '♣', '♥'], ink = c => c === 3 || c === 8 ? '#2b2b2b' : '#fff';
const COAST = [[58.6, -5], [58.6, -3.1], [58, -3.9], [57.7, -4], [57.65, -3], [57.7, -2], [57.3, -1.8], [56.6, -2.45], [56.35, -2.8], [56.05, -2.6], [55.9, -2.1], [55, -1.4], [54.6, -1], [54.4, -0.4], [54, -0.1], [53.5, 0.2], [53, 0.35], [52.9, 0.6], [52.95, 1.2],
    [52.6, 1.8], [52.1, 1.65], [51.7, 1.1], [51.5, 0.8], [51.4, 1.45], [51.1, 1.4], [50.9, 0.95], [50.75, 0.2], [50.75, -0.8], [50.7, -1.6], [50.6, -2.4], [50.7, -3], [50.3, -3.55], [50.3, -4.2], [49.95, -5.2], [50.1, -5.75], [50.5, -5], [51, -4.5], [51.2, -4.1], [51.2, -3.1],
    [51.6, -2.75], [51.4, -3.3], [51.6, -4], [51.7, -5.1], [52, -4.9], [52.4, -4.1], [52.8, -4.1], [52.8, -4.6], [53.3, -4.7], [53.35, -3.1], [53.6, -3.1], [54.1, -2.85], [54.1, -3.2], [54.5, -3.6], [54.9, -3.2], [54.7, -4.4], [54.7, -5], [55.3, -4.8], [55.9, -4.9], [55.4, -5.7],
    [56, -5.5], [56.7, -6.2], [57.2, -5.6], [57.8, -5.8]].map(([lat, lon]) => [(lon + 1.95) * 1.27 + MX, (lat - 53.75) * 1.85]);

const town = c => [TOWNS[c][1] + MX, TOWNS[c][2]];
const twin = l => LINES.findIndex((m, k) => k !== l && m[0] === LINES[l][0] && m[1] === LINES[l][1]);
/** Where a line runs: its middle, its direction and how long each carriage is. Two side by side keep apart. */
const RUNS = LINES.map(([a, b, length], l) => {
    const [ax, az] = town(a), [bx, bz] = town(b), d = Math.hypot(bx - ax, bz - az), ux = (bx - ax) / d, uz = (bz - az) / d, t = twin(l), off = t < 0 ? 0 : l < t ? 0.13 : -0.13;
    return { x: (ax + bx) / 2 - uz * off, z: (az + bz) / 2 + ux * off, ux, uz, step: (d - 0.42) / length, length };
});

/** With five players the fifth has the row the new tickets lie in otherwise, and these come after the packs. */
function where(i, s) {
    const row = Math.floor(i / N), c = i % N;
    if (i < LINES.length) return { kind: 'line', k: i };
    if (fuller(s) && townAt(i) >= 0 && townAt(i) < TOWNS.length) return { kind: 'station', k: townAt(i) };
    if (fuller(s) && row === 3 && c >= 7 && c < 10) return { kind: 'turned', k: c - 7 };
    if (row === 3) return c < 5 ? { kind: 'open', k: c } : c === 5 ? { kind: 'pack' } : c === 6 ? { kind: 'tickets' } : s?.players === 5 && c >= 10 && c < 13 ? { kind: 'offer', k: c - 10 } : null;
    if (row === 8 && s?.players !== 5) return c < 3 ? { kind: 'offer', k: c } : null;
    if (row < 4 || row > 8 || fuller(s) && c >= 26) return null; // 26 says how many stations are left
    return { seat: row - 3, ...(c < 9 ? { kind: 'card', k: c } : c < 13 ? { kind: ['cards', 'trains', 'points', 'count'][c - 9] } : { kind: 'held', k: c - 13 }) };
}

const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // 0 is the viewer, then the others from top to bottom

function place(i, s) {
    const w = where(i, s), k = w.k ?? 0;
    switch (w.kind) {
        case 'line': return [RUNS[k].x, RUNS[k].z];
        case 'open': return [1.55 + k * 1.5, 6.6];
        case 'pack': return [9, 6.6];
        case 'tickets': return [10.25, 6.6];
        case 'station': return town(k);
        case 'turned': return [3.6 + k * 1.7, -1.35];
        case 'offer': return [2.45 + k * 3.25, -1.35];
    }
    const r = across(w.seat, s), z = !r ? 1.7 : s.players === 5 ? 5.45 - (r - 1) * 0.9 : 5.3 - (r - 1);
    if (w.kind === 'card') return r ? [10, -8.5] : [1.4 + k * 1.1, 0.35];
    if (w.kind === 'held') return r ? [10, -8.5] : [2 + (k % 4) * 2.5, -2.95 - Math.floor(k / 4) * 1.02];
    return [{ points: 1.75, trains: 4.25, cards: 6.75, count: 9.25 }[w.kind], z];
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2, full = fuller(s);
    const board = startBoard(B, scene, mats, {
        name: `branch-lines-${n}${full ? '-full' : ''}`, w: W, d: D, res: 78, wood: ['#4f3a26', '#2c1f12', 73], beta: 0.3,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#8fb6c4', 'rgba(20,60,90,0.08)', 'rgba(255,255,255,0.10)', 16000);
            // The land, with a softened coast.
            const pts = COAST.map(([x, z]) => px(x, z)), mid = (p, q) => [(p[0] + q[0]) / 2, (p[1] + q[1]) / 2];
            ctx.beginPath(); ctx.moveTo(...mid(pts[pts.length - 1], pts[0]));
            pts.forEach((p, k) => ctx.quadraticCurveTo(...p, ...mid(p, pts[(k + 1) % pts.length])));
            ctx.closePath(); ctx.lineJoin = 'round';
            ctx.strokeStyle = 'rgba(255,255,255,0.35)'; ctx.lineWidth = 1.15 * res; ctx.stroke();
            ctx.strokeStyle = '#d9d3ae'; ctx.lineWidth = 0.85 * res; ctx.stroke();
            ctx.fillStyle = '#d9d3ae'; ctx.fill();
            // The panel for the cards.
            const [x0, y0] = px(0.55, 7.65); ctx.fillStyle = 'rgba(38,45,52,0.92)'; roundRect(ctx, x0, y0, 10.25 * res, 15.3 * res, 18); ctx.fill();
            const say = (t, x, z) => text(ctx, t, ...px(x, z), 0.24 * res, 'rgba(255,240,205,0.75)', { weight: 600 });
            say('your cards', 1.5, 1.02); say('your tickets', 1.62, -2.27); say('pack', 9, 7.3); say('tickets', 10.25, 7.3); say('open cards', 1.55, 7.3);
            RUNS.forEach((r, l) => {
                const boat = full ? ferry(l) : 0, dug = full && tunnel(l), c = boat ? 0 : LINES[l][3], [cx, cy] = px(r.x, r.z);
                ctx.save(); ctx.translate(cx, cy); ctx.rotate(-Math.atan2(r.uz, r.ux));
                if (dug) { // a dark hill over the line, with a stone edge
                    const w = (r.length * r.step + 0.1) * res, h = 0.4 * res;
                    ctx.fillStyle = '#4b3b2c'; roundRect(ctx, -w / 2, -h / 2, w, h, h * 0.45); ctx.fill();
                    ctx.strokeStyle = '#1d1610'; ctx.lineWidth = 4; ctx.setLineDash([9, 6]); ctx.stroke(); ctx.setLineDash([]);
                }
                if (boat) { ctx.strokeStyle = 'rgba(255,255,255,0.9)'; ctx.lineWidth = 3; for (const y of [-0.2, 0.2]) { ctx.beginPath(); for (let x = -r.length * r.step * res / 2; x <= r.length * r.step * res / 2; x += 4) ctx.lineTo(x, y * res + Math.sin(x / 7) * 3); ctx.stroke(); } }
                for (let k = 0; k < r.length; k++) {
                    const w = (r.step - 0.06) * res, h = 0.21 * res, x = (k - (r.length - 1) / 2) * r.step * res;
                    // Open spaces are only outlined in their colour, so that they can't be taken for carriages.
                    ctx.fillStyle = 'rgba(30,25,15,0.8)'; roundRect(ctx, x - w / 2 - 1.5, -h / 2 - 1.5, w + 3, h + 3, 4); ctx.fill();
                    ctx.fillStyle = HEX[c]; roundRect(ctx, x - w / 2, -h / 2, w, h, 3); ctx.fill();
                    ctx.fillStyle = c === 8 ? '#fffdf6' : c ? '#f4eeda' : '#b9b5aa'; roundRect(ctx, x - w / 2 + 4, -h / 2 + 4, w - 8, h - 8, 2); ctx.fill();
                    if (c || k < boat) text(ctx, SIGN[c], x, 1, (k < boat ? 0.2 : 0.15) * res, k < boat ? '#7a1f14' : c === 8 ? '#77736a' : HEX[c], { font: 'sans-serif' });
                }
                ctx.restore();
            });
            TOWNS.forEach(([name], c) => {
                const [x, y] = px(...town(c));
                ctx.fillStyle = '#fff'; ctx.strokeStyle = '#6b1f1a'; ctx.lineWidth = 4; ctx.beginPath(); ctx.arc(x, y, 0.15 * res, 0, 7); ctx.fill(); ctx.stroke();
            });
            TOWNS.forEach(([name], c) => {
                const [x, y] = px(...town(c)), below = [4, 12, 21, 22, 23, 27, 28, 29].includes(c);
                ctx.lineWidth = 4; ctx.strokeStyle = 'rgba(255,252,235,0.92)'; ctx.font = `700 ${0.25 * res}px Georgia, serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.strokeText(name, x, y + (below ? 0.32 : -0.3) * res); ctx.fillStyle = '#2a1a12'; ctx.fillText(name, x, y + (below ? 0.32 : -0.3) * res);
            });
        },
    });
    for (let i = 0; i < 9 * N; i++) {
        const w = where(i, s);
        if (!w || (w.seat ?? 1) > n) continue;
        const far = w.seat && across(w.seat, s) > 0;
        const [a, b] = { line: [0.62, 0.62], station: [0.42, 0.42], turned: [1.5, 1.1], open: [1.4, 0.95], pack: [1.15, 0.95], tickets: [1.05, 0.95], offer: [3.1, 1.3], card: far ? [0.1, 0.1] : [1, 0.75], held: far ? [0.1, 0.1] : [2.4, 0.95] }[w.kind] ?? [2.2, 0.85];
        board.spot(i, ...place(i, s), a, b);
    }
    return board;
}

function drawCard(ctx, c, w, h) {
    ctx.fillStyle = '#f7efd9'; ctx.fillRect(0, 0, w, h);
    if (c === 0) { const g = ctx.createLinearGradient(0, 0, w, 0); [1, 2, 3, 4, 5, 6].forEach((k, j) => g.addColorStop(j / 5, HEX[k])); ctx.fillStyle = g; } else ctx.fillStyle = HEX[c];
    roundRect(ctx, w * 0.05, h * 0.07, w * 0.9, h * 0.86, h * 0.1); ctx.fill();
    ctx.font = `${h * 0.55}px sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillStyle = '#000'; ctx.fillText(c === 0 ? '🚂' : '🚃', w * 0.56, h * 0.52);
    text(ctx, SIGN[c], w * 0.17, h * 0.27, h * 0.27, ink(c), { font: 'sans-serif' });
}

function drawTicket(ctx, t, w, h) {
    const [a, b] = PAIRS[t];
    ctx.fillStyle = '#f3e6c2'; ctx.fillRect(0, 0, w, h); ctx.strokeStyle = '#8a5a2c'; ctx.lineWidth = h * 0.05; ctx.strokeRect(h * 0.05, h * 0.05, w - h * 0.1, h * 0.9);
    text(ctx, TOWNS[a][0], w * 0.42, h * 0.3, h * 0.25, '#2a1a12'); text(ctx, TOWNS[b][0], w * 0.42, h * 0.7, h * 0.25, '#2a1a12');
    ctx.fillStyle = '#6b1f1a'; ctx.beginPath(); ctx.arc(w * 0.87, h * 0.5, h * 0.27, 0, 7); ctx.fill(); text(ctx, `${POINTS[t]}`, w * 0.87, h * 0.52, h * 0.3, '#fff');
}

/** Worth as much as the shortest way between the two is long. */
const POINTS = (() => {
    const far = TOWNS.map((_, a) => TOWNS.map((__, b) => a === b ? 0 : 99));
    LINES.forEach(([a, b, n]) => { far[a][b] = far[b][a] = Math.min(far[a][b], n); });
    TOWNS.forEach((_, k) => TOWNS.forEach((__, a) => TOWNS.forEach((___, b) => { far[a][b] = Math.min(far[a][b], far[a][k] + far[k][b]); })));
    return PAIRS.map(([a, b]) => far[a][b]);
})();

function piece(f, kind, owner, variant) {
    const [k, a, b, lift, x, z] = variant.split('|'), n = +a, w = +b, root = f.root('branch-line');
    let node;
    if (k === 'none') return root;
    if (k === 'line') {
        const r = RUNS[n], hex = f.ownerHex(owner);
        node = f.root('carriages');
        for (let j = 0; j < r.length; j++) {
            const box = f.B.MeshBuilder.CreateBox('carriage', { width: r.step - 0.07, height: 0.22, depth: 0.27 }, f.scene), roof = f.B.MeshBuilder.CreateBox('roof', { width: r.step - 0.2, height: 0.06, depth: 0.17 }, f.scene);
            for (const [m, y] of [[box, 0.13], [roof, 0.27]]) { m.position.set((j - (r.length - 1) / 2) * r.step, y, 0); m.material = f.mats.plastic(m === box ? hex : '#f6efdc', { gloss: 0.6 }); m.parent = node; }
        }
        node.parent = root; node.rotation.y = -Math.atan2(r.uz, r.ux);
        return root;
    }
    if (k === 'station') {
        const hex = f.ownerHex(owner);
        const add = (make, y, colour) => { const m = make; m.position.y = y; m.material = f.mats.plastic(colour, { gloss: 0.55 }); m.parent = root; };
        add(f.B.MeshBuilder.CreateCylinder('platform', { diameter: 0.52, height: 0.08, tessellation: 28 }, f.scene), 0.05, '#f6efdc');
        add(f.B.MeshBuilder.CreateBox('station', { width: 0.32, height: 0.26, depth: 0.24 }, f.scene), 0.22, hex);
        const roof = f.B.MeshBuilder.CreateCylinder('station-roof', { diameter: 0.34, height: 0.38, tessellation: 3 }, f.scene);
        add(roof, 0.4, hex); roof.rotation.z = Math.PI / 2; roof.rotation.x = -Math.PI / 2;
        return root;
    }
    if (['points', 'trains', 'cards', 'count'].includes(k)) node = plate(f, owner, n, { points: 'points', trains: b > 0 ? `carriages, ${b - 1} station${b === '2' ? '' : 's'}` : 'carriages left', cards: 'cards', count: 'tickets' }[k], { w: 2.3, d: 0.85 });
    else if (k === 'ticket') {
        node = slab(f, `ticket-${n}-${w}`, { w, d: w * 0.4, h: 0.05, body: '#f3e6c2', res: 230 / w, draw: (ctx, cw, ch) => drawTicket(ctx, n, cw, ch) });
        // A gold ring round both its towns on the map.
        if (x) PAIRS[n].forEach(c => {
            const ring = f.B.MeshBuilder.CreateTorus('ticket-town', { diameter: 0.46, thickness: 0.07, tessellation: 24 }, f.scene), [tx, tz] = town(c);
            ring.position.set(tx - +x, 0.05, tz - +z); ring.material = f.mats.plastic('#e8b526', { gloss: 0.7 }); ring.parent = root;
        });
    } else {
        const back = k === 'pack' || k === 'tickets';
        node = slab(f, `rail-${k}-${n}-${w}`, {
            w, d: w * 0.68, h: back ? 0.04 + n * 0.006 : 0.05, body: '#f2e7cb', res: 170 / w, gloss: 0.35,
            draw: back ? (ctx, cw, ch) => { backPattern(ctx, cw, ch, k === 'pack' ? '#31506b' : '#7a4a22', 'rgba(255,230,170,0.4)'); ctx.fillStyle = 'rgba(20,16,10,0.75)'; ctx.beginPath(); ctx.arc(cw / 2, ch / 2, ch * 0.36, 0, 7); ctx.fill(); text(ctx, a, cw / 2, ch / 2, ch * 0.4, '#ffe9b0'); }
                : (ctx, cw, ch) => { const [c, many] = [n % 10, Math.floor(n / 10)]; drawCard(ctx, c, cw, ch); if (many) { ctx.fillStyle = '#221d16'; ctx.beginPath(); ctx.arc(cw * 0.83, ch * 0.76, ch * 0.24, 0, 7); ctx.fill(); text(ctx, `${many}`, cw * 0.83, ch * 0.78, ch * 0.34, '#fff'); } },
        });
    }
    node.parent = root; node.position.y = +lift || 0;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i, s), n = s.counts[i] ?? 0;
        if (!w) return 'none|0|0|0';
        switch (w.kind) {
            case 'line': return `line|${i}|0|0`;
            case 'station': return n ? 'station|1|0|0' : 'none|0|0|0';
            case 'turned': return n ? `card|${n - 1}|1.45|0` : 'none|0|0|0';
            case 'open': return `card|${n - 1}|1.38|0`;
            case 'pack': return `pack|${n}|1.12|0`;
            case 'tickets': return `tickets|${n}|1.02|0`;
            case 'offer': { const [x, z] = place(i, s); return n ? `ticket|${n % PICKED - 1}|3|${n > PICKED ? 0.35 : 0}|${x}|${z}` : 'none|0|0|0'; }
        }
        const near = across(w.seat, s) === 0;
        if (w.kind === 'card') return near && n ? `card|${n * 10 + w.k}|1|0` : 'none|0|0|0';
        if (w.kind === 'held') { const [x, z] = place(i, s); return near && n ? `ticket|${n - 1}|2.35|0|${x}|${z}` : 'none|0|0|0'; }
        return `${w.kind}|${n}|${w.kind === 'trains' && fuller(s) ? (s.counts[(w.seat + 3) * N + 26] ?? 0) + 1 : 0}|0`;
    },
    sync(r, s, next) {
        const moved = swapPieces(r, next).filter(([i, was, now]) => ['open', 'line', 'offer', 'station', 'turned'].includes(where(i, s)?.kind) && now && was?.variant.split('|')[1] !== now.variant.split('|')[1]);
        flyIn(r, moved, v => v.split('|').slice(0, 2).join(), { drop: 0.6, height: 0.5 });
        return true;
    },
    mark(r, i, s) { const w = where(i, s ?? r.state); if (w.kind === 'line') r.ring(i, (s ?? r.state)?.counts?.[CHOSEN] === i + 1 ? '#ffffff' : r.colours.valid, 0.5, 0.1); else r.ring(i, r.colours.valid, w.kind === 'offer' ? 1.3 : w.kind === 'station' ? 0.38 : 0.95, 0.07); },
};
