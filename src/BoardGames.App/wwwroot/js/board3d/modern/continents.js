// Continents: a map of the world with a token on each region, and plates, dice and your cards along the foot. The cells
// must match ContinentsRules, and the regions Conquest.
import { startBoard, speckle, slab, swapPieces, flyIn, roundRect, text } from './kit.js';
import { REGIONS } from './continentsMap.js';

const N = 20, DICE = 2 * N, WORTH = DICE + 5, HAND = 12, MISSION = 16, W = 22.4, D = 15.6, K = W / 826, X0 = 132, Y0 = -8;
const HEX = ['#c98a4b', '#7fae57', '#6f8fc4', '#d8b84a', '#a983bd', '#58b0a0'], BONUS = [5, 2, 5, 3, 7, 2], NAMES = ['North America', 'South America', 'Europe', 'Africa', 'Asia', 'Oceania'];
const SEA = [[2, 3], [3, 11], [11, 12], [11, 13], [12, 13], [12, 14], [14, 18], [16, 18], [16, 19], [16, 24], [8, 20], [22, 24], [29, 33], [31, 33], [34, 35], [35, 36], [35, 37], [36, 38], [38, 39]];
const CARDS = [['🥾', 'scout'], ['🐎', 'rider'], ['💣', 'cannon'], ['🚩', 'any']], KIND = card => card >= 40 ? 3 : card % 3;

const MISSIONS = [['hold 18 regions', 'with 2 armies in each'], ['hold 24 regions', ''], ['hold Asia and', 'South America'], ['hold Asia and Africa', ''], ['hold North America', 'and Africa'], ['hold North America', 'and Oceania'], ['Europe, South America', 'and any third'], ['Europe, Oceania', 'and any third']];

const at = (x, y) => [(x - X0) * K - W / 2, D / 2 - (y - Y0) * K];
const SHAPES = REGIONS.map(r => r[4].split(' ').map(ring => { const v = ring.split(',').map(Number), pts = []; for (let k = 0; k < v.length; k += 2) pts.push([v[k], v[k + 1]]); return pts; }));
const BOX = SHAPES.map(rings => { const xs = rings.flat().map(p => p[0]), ys = rings.flat().map(p => p[1]); return [Math.min(...xs) - 1, Math.min(...ys) - 1, Math.max(...xs) + 1, Math.max(...ys) + 1]; });

/** The outline of a region as a path, each point put through `to`. */
function trace(ctx, r, to) {
    ctx.beginPath();
    for (const ring of SHAPES[r]) { ring.forEach((p, k) => k ? ctx.lineTo(...to(p[0], p[1])) : ctx.moveTo(...to(p[0], p[1]))); ctx.closePath(); }
}

function sheet(w, h) { const c = document.createElement('canvas'); c.width = w; c.height = h; return c; }

/** A shape drawn in on every side by so many pixels, in a colour. */
function shrunk(shape, inset, colour) {
    const c = sheet(shape.width, shape.height), x = c.getContext('2d');
    x.drawImage(shape, 0, 0);
    x.globalCompositeOperation = 'destination-in';
    if (inset) for (let k = 0; k < 12; k++) x.drawImage(shape, Math.cos(k * Math.PI / 6) * inset, Math.sin(k * Math.PI / 6) * inset);
    x.globalCompositeOperation = 'source-in';
    x.fillStyle = colour; x.fillRect(0, 0, c.width, c.height);
    return c;
}

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (i < 40) return { kind: 'region', k: i };
    if (row === 2) return c < 5 ? { kind: 'die', k: c } : c === 5 ? { kind: 'worth' } : null;
    if (row < 4 || row > 9) return null;
    return c < HAND ? { seat: row - 3, kind: 'card', k: c } : c === HAND + 1 ? { seat: row - 3, kind: 'plate' } : c === MISSION ? { seat: row - 3, kind: 'mission' } : null;
}

const across = (seat, s) => { const n = s.players ?? 2; return (seat - (s.viewer ?? 1) + n) % n; }; // the viewer first, then the others in turn

function place(i, s) {
    const w = where(i), k = w.k ?? 0;
    switch (w.kind) {
        case 'region': return at(REGIONS[k][2], REGIONS[k][3]);
        case 'die': return k < 3 ? [-10.1 + k * 0.85, -1.9] : [-10.1 + (k - 3) * 0.85, -2.8];
        case 'worth': return [10.1, -6.55];
        case 'plate': return [-9.25 + across(w.seat, s) * 3.7, -4.95];
        case 'mission': return across(w.seat, s) ? [10, -9] : [7.35, -6.6];
        default: return across(w.seat, s) ? [10, -9] : [-10.2 + k * 1.62, -6.6];
    }
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: 'continents', w: W, d: D, res: 76, wood: ['#4a3524', '#2a1c12', 73], beta: 0.32,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#a9c9d6', 'rgba(20,60,90,0.07)', 'rgba(255,255,255,0.12)', 16000);
            const to = (x, y) => px(...at(x, y)), mid = r => to(REGIONS[r][2], REGIONS[r][3]);
            ctx.lineJoin = 'round';
            REGIONS.forEach((_, r) => { trace(ctx, r, to); ctx.strokeStyle = 'rgba(255,255,255,0.4)'; ctx.lineWidth = 0.22 * res; ctx.stroke(); });
            ctx.setLineDash([7, 6]); ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(30,60,90,0.75)';
            const line = (a, b) => { ctx.beginPath(); ctx.moveTo(...a); ctx.lineTo(...b); ctx.stroke(); };
            SEA.forEach(([a, b]) => line(mid(a), mid(b)));
            // Alaska and Kamchatka meet round the back of the map.
            line(mid(0), px(-W / 2, at(0, 30)[1])); line(mid(29), px(W / 2, at(0, 30)[1]));
            ctx.setLineDash([]);
            REGIONS.forEach(([, c], r) => { trace(ctx, r, to); ctx.fillStyle = HEX[c]; ctx.fill(); ctx.strokeStyle = HEX[c]; ctx.lineWidth = 2; ctx.stroke(); });
            // What the continents bring.
            NAMES.forEach((name, c) => {
                const [x, y] = to(402, 312 + c * 15);
                ctx.fillStyle = HEX[c]; ctx.strokeStyle = '#2b3a45'; ctx.lineWidth = 2; roundRect(ctx, x, y - 0.14 * res, 0.42 * res, 0.28 * res, 4); ctx.fill(); ctx.stroke();
                text(ctx, name, x + 0.55 * res, y, 0.27 * res, '#1f2d38', { align: 'left' }); text(ctx, `+${BONUS[c]}`, x + 3 * res, y, 0.29 * res, '#1f2d38', { align: 'right' });
            });
            ctx.fillStyle = 'rgba(32,40,48,0.94)'; const [x0, y0] = px(-W / 2, -4.25); ctx.fillRect(x0, y0, W * res, 4 * res);
            text(ctx, 'next set', ...px(10.1, -7.42), 0.22 * res, '#e9dfc6');
        },
    });
    for (let i = 0; i < 10 * N; i++) {
        const w = where(i);
        if (!w || (w.seat ?? 1) > n || (w.kind === 'mission' && s.variant !== 3)) continue;
        const [a, b] = { region: [0.85, 0.75], die: [0.7, 0.7], worth: [1.3, 1.5], plate: [3.5, 1] }[w.kind] ?? (across(w.seat, s) ? [0.1, 0.1] : [w.kind === 'mission' ? 3.4 : 1.5, 1.7]);
        board.spot(i, ...place(i, s), a, b);
    }
    return board;
}

const PIPS = { 1: [[0, 0]], 2: [[-1, -1], [1, 1]], 3: [[-1, -1], [0, 0], [1, 1]], 4: [[-1, -1], [1, 1], [-1, 1], [1, -1]], 5: [[-1, -1], [1, 1], [-1, 1], [1, -1], [0, 0]], 6: [[-1, -1], [1, 1], [-1, 1], [1, -1], [-1, 0], [1, 0]] };

function piece(f, kind, owner, variant) {
    const [k, a, b, c, d] = variant.split('|'), n = +a, root = f.root('continents'), B = f.B;
    let node;
    if (k === 'none') return root;
    if (k === 'region') {
        const hex = owner ? f.ownerHex(owner) : '#9a9a94', [x0, y0, x1, y1] = BOX[n], many = +b, res = 72;
        const land = B.MeshBuilder.CreateGround('land', { width: (x1 - x0) * K, height: (y1 - y0) * K }, f.scene);
        const [mx, mz] = at((x0 + x1) / 2, (y0 + y1) / 2), [tx, tz] = at(REGIONS[n][2], REGIONS[n][3]);
        land.position.set(mx - tx, 0.004 + n * 0.0002, mz - tz); land.isPickable = false; land.parent = root;
        land.material = f.mats.canvas(`continents-${n}-${hex}`, Math.ceil((x1 - x0) * K * res), Math.ceil((y1 - y0) * K * res), (ctx, cw, ch) => {
            // The whole region as one shape, without the borders of the countries in it; a dark edge, then the continent's colour, then the holder's.
            const whole = sheet(cw, ch), wc = whole.getContext('2d');
            trace(wc, n, (x, y) => [(x - x0) * K * res, (y - y0) * K * res]);
            wc.fill(); wc.lineWidth = 2.5; wc.lineJoin = 'round'; wc.stroke();
            ctx.clearRect(0, 0, cw, ch);
            for (const [inset, colour] of [[0, '#20262c'], [2, HEX[REGIONS[n][1]]], [6, hex]]) ctx.drawImage(shrunk(whole, inset, colour), 0, 0);
        }, { alpha: true, gloss: 0.05 });
        const tall = 0.1 + Math.min(many, 30) * 0.012, disc = B.MeshBuilder.CreateCylinder('armies', { diameterTop: 0.6, diameterBottom: 0.66, height: tall, tessellation: 28 }, f.scene);
        disc.position.y = tall / 2; disc.material = f.mats.plastic(hex, { gloss: 0.5 }); disc.parent = root;
        const face = B.MeshBuilder.CreateGround('armies-face', { width: 0.6, height: 0.6 }, f.scene);
        face.position.y = tall + 0.004; face.parent = root;
        face.material = f.mats.canvas(`continents-armies-${many}`, 96, 96, (ctx, cw) => { ctx.clearRect(0, 0, cw, cw); ctx.fillStyle = 'rgba(12,14,18,0.78)'; ctx.beginPath(); ctx.arc(cw / 2, cw / 2, cw * 0.43, 0, 7); ctx.fill(); if (many) text(ctx, `${many}`, cw / 2, cw * 0.52, cw * (many > 99 ? 0.36 : 0.54), '#fff', { font: 'Arial, sans-serif', weight: 800 }); }, { alpha: true, gloss: 0.1, emissive: 0.15 });
        return root;
    }
    if (k === 'die') {
        const attack = b === '1', body = attack ? '#b3261e' : '#f4f0e6', ink = attack ? '#fff' : '#1f2d38';
        node = slab(f, `continents-die-${n}-${b}`, { w: 0.66, d: 0.66, h: 0.42, body, res: 130, draw: (ctx, cw, ch) => { ctx.fillStyle = body; ctx.fillRect(0, 0, cw, ch); ctx.fillStyle = ink; (PIPS[n] ?? []).forEach(([x, z]) => { ctx.beginPath(); ctx.arc(cw / 2 + x * cw * 0.25, ch / 2 + z * ch * 0.25, cw * 0.1, 0, 7); ctx.fill(); }); } });
    } else if (k === 'worth') {
        node = slab(f, `continents-worth-${n}`, { w: 1.2, d: 1.2, h: 0.06, body: '#d9b35a', res: 110, draw: (ctx, cw, ch) => { ctx.fillStyle = '#d9b35a'; ctx.fillRect(0, 0, cw, ch); text(ctx, `+${n}`, cw / 2, ch * 0.52, ch * 0.5); } });
    } else if (k === 'mission') {
        node = slab(f, `continents-mission-${n}-${b}`, { w: 3.3, d: 1.62, h: 0.05, body: '#2f3b46', res: 110, draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#2f3b46'; ctx.fillRect(0, 0, cw, ch); ctx.strokeStyle = '#d9b35a'; ctx.lineWidth = 4; roundRect(ctx, 9, 9, cw - 18, ch - 18, 10); ctx.stroke();
            const own = n >= 9 && n - 8 === +b, lines = own ? MISSIONS[1] : n >= 9 ? ['knock out', ''] : MISSIONS[n - 1];
            text(ctx, 'your mission', cw / 2, ch * 0.22, ch * 0.14, '#d9b35a');
            lines.forEach((line, j) => text(ctx, line, cw / 2, ch * (0.48 + j * 0.24), Math.min(ch * 0.2, cw * 1.7 / Math.max(1, line.length)), '#fff'));
            if (n >= 9 && !own) { ctx.fillStyle = f.ownerHex(n - 8); roundRect(ctx, cw * 0.3, ch * 0.62, cw * 0.4, ch * 0.22, 8); ctx.fill(); text(ctx, `player ${n - 8}`, cw / 2, ch * 0.735, ch * 0.16, '#fff'); }
        } });
    } else if (k === 'card') {
        const j = KIND(n), region = REGIONS[n];
        node = slab(f, `continents-card-${n}`, { w: 1.42, d: 1.62, h: 0.05, body: '#f2ead2', res: 120, draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#f2ead2'; ctx.fillRect(0, 0, cw, ch); ctx.fillStyle = region ? HEX[region[1]] : '#d9b35a'; roundRect(ctx, 7, 7, cw - 14, ch * 0.66, 10); ctx.fill();
            text(ctx, CARDS[j][0], cw / 2, ch * 0.32, ch * 0.36, '#000', { font: 'sans-serif' }); text(ctx, CARDS[j][1], cw / 2, ch * 0.61, ch * 0.11, '#1d1a16');
            text(ctx, region ? region[0] : 'any kind', cw / 2, ch * 0.84, Math.min(ch * 0.125, cw * 1.75 / (region ? region[0].length : 8)));
        } });
    } else {
        const hex = f.ownerHex(owner);
        node = slab(f, `continents-plate-${hex}-${a}-${b}-${c}-${d}`, { w: 3.5, d: 1, h: 0.07, body: hex, res: 100, draw: (ctx, cw, ch) => {
            ctx.fillStyle = hex; ctx.fillRect(0, 0, cw, ch); ctx.fillStyle = 'rgba(0,0,0,0.25)'; roundRect(ctx, 5, 5, cw - 10, ch - 10, 12); ctx.fill();
            [[a, 'regions'], [b, 'armies'], [`+${d}`, 'a turn'], [c, 'cards']].forEach(([v, word], j) => { const x = cw * (0.14 + j * 0.24); text(ctx, n ? v : '–', x, ch * 0.42, ch * 0.44, '#fff'); text(ctx, word, x, ch * 0.78, ch * 0.2, 'rgba(255,255,255,0.92)', { weight: 600 }); });
        } });
    }
    node.parent = root;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i), n = s.counts[i] ?? 0;
        if (!w) return 'none|0';
        switch (w.kind) {
            case 'region': return `region|${w.k}|${n}`;
            case 'die': return n ? `die|${n}|${w.k < 3 ? 1 : 0}` : 'none|0';
            case 'worth': return `worth|${n}`;
            case 'plate': return `plate|${n}|${s.counts[i + 1]}|${s.counts[i - 1]}|${s.counts[i + 2]}`;
            case 'mission': return across(w.seat, s) === 0 && n ? `mission|${n}|${w.seat}` : 'none|0';
            default: return across(w.seat, s) === 0 && n ? `card|${n - 1}` : 'none|0';
        }
    },
    sync(r, s, next) {
        const dice = [0, 1, 2, 3, 4].some(k => next.get(DICE + k) && next.get(DICE + k).variant !== r.pieces.get(DICE + k)?.variant);
        const moved = swapPieces(r, next).filter(([i, was, now]) => now && !now.variant.startsWith('none') && ['die', 'card'].includes(where(i)?.kind));
        flyIn(r, moved, v => v, { drop: 0.6, height: 0.5, sound: dice ? 'dice' : 'land' });
        return true;
    },
    mark(r, i) { const w = where(i); r.ring(i, r.colours.valid, w.kind === 'region' ? 0.74 : 0.9, 0.06); },
};
