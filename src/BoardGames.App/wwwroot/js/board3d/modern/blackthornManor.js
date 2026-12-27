// Blackthorn Manor: the house on the left, the notebook on the right and your cards along the foot. The cells must match
// BlackthornManorRules, and the house Mystery.
import { startBoard, speckle, slab, swapPieces, flyIn, hop, roundRect, text } from './kit.js';

const N = 30, PEOPLE = 16 * N, DICE = PEOPLE + 6, FOUND = PEOPLE + 9, OPEN = PEOPLE + 12, LIST = 17 * N, HAND = 18 * N, NOTES = 21 * N, PICK = 29 * N + 6, MARKING = PICK + 4;
/** Where a player's own marks on a card are kept, right of the house. */
const markCell = (seat, c) => { const k = (seat - 1) * 21 + c; return Math.floor(k / 8) * N + 22 + k % 8; };
const W = 22.6, D = 15, S = 0.645, WIDE = 22, HIGH = 16, LEFT = -11.05, TOP = 7.25, ROW = 0.555;
const PLAN = [
    'AAAAAA..BBBBBB...CCCCC', 'AAAAAA..BBBBBB...CCCCC', 'AAAAAA..BBBBBB...CCCCC', 'AAAAA...BBBBBB...CCCCC', '........BBBBBB........', '......................',
    'DDDDDD...EEEEE..FFFFFF', 'DDDDDD...EEEEE..FFFFFF', 'DDDDDD...EEEEE..FFFFFF', 'DDDDDD...EEEEE..FFFFFF', '.........EEEEE..FFFFFF', '......................',
    'GGGGG...HHHHHH........', 'GGGGG..HHHHHHHH..IIIII', 'GGGGG..HHHHHHHH..IIIII', 'GGGGG..HHHHHHHH..IIIII',
];
const DOORS = [[3, 5, 0], [4, 2, 0], [4, 7, 1], [5, 11, 1], [2, 14, 1], [4, 18, 2], [5, 3, 3], [8, 6, 3], [5, 10, 4], [8, 14, 4], [11, 11, 4], [5, 19, 5], [9, 15, 5], [11, 3, 6], [13, 5, 6], [11, 9, 7], [14, 6, 7], [14, 15, 7], [12, 18, 8]];
const SPOT = [[1, 2], [2, 10], [1, 19], [7, 2], [8, 11], [8, 18], [13, 2], [14, 10], [14, 19]].map(([r, c]) => r * WIDE + c);
const NAMES = ['Lady Blackthorn', 'Doctor Quill', 'Captain Storm', 'Miss Larkspur', 'Mister Penhallow', 'Cook Barley', 'Teapot', 'Violin', 'Boot', 'Flowerpot', 'Globe', 'Clock', 'Kitchen', 'Music room', 'Winter garden', 'Dining room', 'Great hall', 'Library', 'Study', 'Gallery', 'Cellar'];
const ICON = ['👑', '🩺', '⚓', '🌸', '🎩', '🥄', '🫖', '🎻', '🥾', '🪴', '🌍', '🕰️', '🍳', '🎹', '🌿', '🍽️', '🏰', '📚', '🕯️', '🖼️', '🍷'];
const FLOOR = ['#d8c9a8', '#a8564b', '#9dba8a', '#b98452', '#c9b37e', '#6f8a63', '#5f7f9a', '#8d6a9a', '#8b8379'];
const letter = (r, c) => PLAN[r]?.[c] ?? ' ', roomAt = (r, c) => 'ABCDEFGHI'.indexOf(letter(r, c));
const square = (r, c) => [LEFT + (c + 0.5) * S, TOP - (r + 0.5) * S];
/** Each room's box in squares: top row, left column, bottom row, right column. */
const BOX = SPOT.map((_, k) => { const b = [99, 99, -1, -1]; for (let r = 0; r < HIGH; r++) for (let c = 0; c < WIDE; c++) if (roomAt(r, c) === k) { b[0] = Math.min(b[0], r); b[1] = Math.min(b[1], c); b[2] = Math.max(b[2], r); b[3] = Math.max(b[3], c); } return b; });
const middle = k => { const [t, l, b, r] = BOX[k], [x0, z0] = square(t, l), [x1, z1] = square(b, r); return [(x0 + x1) / 2, (z0 + z1) / 2]; };
/** Where person k stands: on a square, or in their own part of a room. */
function stand(place, k) {
    const room = SPOT.indexOf(place);
    if (room < 0) return square(Math.floor(place / WIDE), place % WIDE);
    const [x, z] = middle(room);
    return [x + (k % 3 - 1) * 0.85, z - 0.1 - Math.floor(k / 3) * 0.72];
}
const line = c => TOP - 1.05 - c * ROW - Math.floor(c >= 6) * 0.16 - Math.floor(c >= 12) * 0.16, column = q => 7.35 + q * 0.64;

function where(i) {
    const row = Math.floor(i / N), c = i % N;
    if (row < HIGH) return c < WIDE && (letter(row, c) === '.' || SPOT.includes(row * WIDE + c)) ? { kind: 'square', k: row * WIDE + c } : null;
    if (row === 16) return c < 6 ? { kind: 'person', k: c } : c < 8 ? { kind: 'die', k: c - 6 } : c >= 12 && c < 16 ? { kind: 'open', k: c - 12 } : null;
    if (row === 17) return c < 21 ? { kind: 'line', k: c } : null;
    if (i < NOTES) { const p = Math.floor((i - HAND) / 10), k = (i - HAND) % 10; return p < 6 && k < 7 ? { seat: p + 1, kind: 'card', k } : null; }
    if (row > 26) return null;
    return { seat: row - 20, ...(c < 21 ? { kind: 'note', k: c } : c === 21 ? { kind: 'head' } : c === 23 ? { kind: 'shown' } : { kind: 'none' }) };
}

const mine = (w, s) => w.seat === (s.viewer ?? 1);

function place(i, s) {
    const w = where(i), k = w.k ?? 0;
    switch (w.kind) {
        case 'square': return SPOT.includes(k) ? middle(SPOT.indexOf(k)) : square(Math.floor(k / WIDE), k % WIDE);
        case 'die': return [4.35 + k * 0.85, -6.35];
        case 'open': return [-1.1 + k * 1.3, -5.6];
        case 'line': return [5.15, line(k)];
        case 'head': return [column(w.seat - 1), TOP - 0.45];
        case 'card': return mine(w, s) ? [-10.35 + k * 1.3, -5.6] : [0, -9];
        case 'note': return mine(w, s) ? [column(0) + 1.6, line(k)] : [0, -9];
        case 'shown': return mine(w, s) ? [10.1, -6.35] : [0, -9];
        default: return [0, 0];
    }
}

function build(B, scene, mats, s) {
    const n = s.players ?? 2;
    const board = startBoard(B, scene, mats, {
        name: `manor-${n}`, w: W, d: D, res: 76, wood: ['#3d2a1c', '#20140c', 73], beta: 0.3,
        draw: (ctx, px, res) => {
            speckle(ctx, W * res, D * res, '#31402f', 'rgba(0,0,0,0.12)', 'rgba(255,255,255,0.04)', 14000);
            const u = S * res, box = (r, c) => px(LEFT + c * S, TOP - r * S);
            for (let r = 0; r < HIGH; r++) for (let c = 0; c < WIDE; c++) {
                const [x, y] = box(r, c), k = roomAt(r, c);
                ctx.fillStyle = k < 0 ? (r + c) % 2 ? '#e4d7b8' : '#d2c19b' : FLOOR[k]; ctx.fillRect(x, y, u + 1, u + 1);
                if (k < 0) { ctx.strokeStyle = 'rgba(90,70,40,0.35)'; ctx.lineWidth = 1; ctx.strokeRect(x, y, u, u); }
                else if (k % 2 === 0) { ctx.fillStyle = 'rgba(255,255,255,0.07)'; if ((r + c) % 2) ctx.fillRect(x, y, u, u); }
                else { ctx.fillStyle = 'rgba(0,0,0,0.09)'; ctx.fillRect(x, y + u * 0.48, u, 2); ctx.fillRect(x, y + u - 1, u, 2); }
            }
            // Walls between a room and anything else, with a gap at each door.
            ctx.lineCap = 'round';
            for (let r = 0; r < HIGH; r++) for (let c = 0; c < WIDE; c++) for (const [dr, dc] of [[0, 1], [1, 0], [0, -1], [-1, 0]]) {
                const k = roomAt(r, c); if (k < 0 || roomAt(r + dr, c + dc) === k) continue;
                const [x, y] = box(r + (dr > 0 ? 1 : 0), c + (dc > 0 ? 1 : 0)), door = DOORS.some(d => d[0] === r + dr && d[1] === c + dc && d[2] === k);
                if (door) { ctx.fillStyle = '#f3d27a'; if (dr) ctx.fillRect(x + u * 0.12, y - 5, u * 0.76, 10); else ctx.fillRect(x - 5, y + u * 0.12, 10, u * 0.76); continue; }
                ctx.strokeStyle = '#33231a'; ctx.lineWidth = 8; ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + (dr ? u : 0), y + (dr ? 0 : u)); ctx.stroke();
            }
            SPOT.forEach((_, k) => {
                const [cx, cz] = middle(k), [x, y] = px(cx, cz), top = box(BOX[k][0], 0)[1];
                ctx.globalAlpha = 0.3; text(ctx, ICON[12 + k], x, y + 0.35 * res, 1.25 * res, '#000', { font: 'sans-serif' }); ctx.globalAlpha = 1;
                const size = 0.32 * res; ctx.font = `700 ${size}px Georgia, serif`; const w = ctx.measureText(NAMES[12 + k]).width + 16;
                ctx.fillStyle = 'rgba(30,20,12,0.78)'; roundRect(ctx, x - w / 2, top + 10, w, size * 1.35, 6); ctx.fill(); text(ctx, NAMES[12 + k], x, top + 10 + size * 0.72, size, '#ffeec4');
            });
            // The secret passages, in the corners of the four rooms that have one.
            [[0, 0, '↘'], [0, 21, '↙'], [15, 0, '↗'], [15, 21, '↖']].forEach(([r, c, arrow]) => { const [x, y] = box(r, c); ctx.fillStyle = '#1b1410'; roundRect(ctx, x + 6, y + 6, u - 12, u - 12, 6); ctx.fill(); text(ctx, arrow, x + u / 2, y + u / 2, u * 0.55, '#f3d27a', { font: 'sans-serif' }); });
            // The notebook.
            const [nx, ny] = px(3.3, TOP + 0.05); ctx.fillStyle = '#f4ecd4'; roundRect(ctx, nx, ny, 7.85 * res, 12.95 * res, 14); ctx.fill();
            text(ctx, 'Notebook', ...px(5.15, TOP - 0.45), 0.42 * res, '#5a2a1c');
            for (let c = 0; c < 21; c++) { ctx.fillStyle = c % 2 ? 'rgba(120,90,50,0.05)' : 'rgba(120,90,50,0.13)'; ctx.fillRect(...px(3.4, line(c) + ROW / 2), 7.65 * res, ROW * res); }
            for (let q = 0; q <= n; q++) { ctx.fillStyle = 'rgba(90,60,30,0.3)'; ctx.fillRect(...px(column(q) - 0.32, TOP - 0.75), 1.5, 12.1 * res); }
            const say = (t, x, z, align = 'left') => text(ctx, t, ...px(x, z), 0.27 * res, '#e9dfc0', { weight: 600, align });
            say('your cards', -10.95, -4.35); say('open to all', -1.75, -4.35); say('shown to you', 9.25, -6.35, 'right');
        },
    });
    for (let i = 0; i < 27 * N; i++) {
        const w = where(i);
        if (!w || w.kind === 'none' || (w.seat ?? 1) > n) continue;
        const room = w.kind === 'square' ? SPOT.indexOf(w.k) : -1, own = mine(w, s);
        const [a, b] = room >= 0 ? [(BOX[room][3] - BOX[room][1] + 0.6) * S, (BOX[room][2] - BOX[room][0] + 0.6) * S]
            : { square: [S * 0.95, S * 0.95], die: [0.7, 0.7], open: [1.2, 1.8], line: [3.5, ROW * 0.95], head: [0.6, 0.6], card: own ? [1.25, 1.9] : [0.1, 0.1], shown: own ? [1.1, 1.4] : [0.1, 0.1] }[w.kind] ?? [0.05, 0.05];
        board.spot(i, ...place(i, s), a, b);
    }
    return board;
}

const PIPS = { 1: [[0, 0]], 2: [[-1, -1], [1, 1]], 3: [[-1, -1], [0, 0], [1, 1]], 4: [[-1, -1], [1, 1], [-1, 1], [1, -1]], 5: [[-1, -1], [1, 1], [-1, 1], [1, -1], [0, 0]], 6: [[-1, -1], [1, 1], [-1, 1], [1, -1], [-1, 0], [1, 0]] };
const GREY = '#8d877a';

function piece(f, kind, owner, variant) {
    const [k, a, b, c] = variant.split('|'), n = +a, root = f.root('manor'), B = f.B;
    if (k === 'none') return root;
    if (k === 'person') {
        const hex = owner ? f.ownerHex(owner) : GREY, [x, z] = stand(n, +b), body = B.MeshBuilder.CreateCylinder('person', { diameterTop: 0.16, diameterBottom: 0.42, height: 0.6, tessellation: 24 }, f.scene);
        const base = B.MeshBuilder.CreateCylinder('person-base', { diameter: 0.52, height: 0.08, tessellation: 28 }, f.scene), head = B.MeshBuilder.CreateSphere('person-head', { diameter: 0.3, segments: 14 }, f.scene);
        for (const [m, y] of [[base, 0.04], [body, 0.36], [head, 0.76]]) { m.position.set(x, y, z); m.material = f.mats.plastic(hex, { gloss: 0.6 }); m.parent = root; }
        return root;
    }
    if (k === 'note') {
        const plane = B.MeshBuilder.CreateGround('notes', { width: 3.84, height: ROW }, f.scene);
        plane.position.y = 0.008; plane.parent = root;
        const marks = +b;
        plane.material = f.mats.canvas(`manor-note-${n}-${marks}`, 384, 56, (ctx, cw, ch) => {
            ctx.clearRect(0, 0, cw, ch);
            for (let q = 0, code = n; code > 0; q++, code = Math.floor(code / 3)) if (code % 3) text(ctx, code % 3 === 2 ? '✔' : '✕', 32 + q * 64, ch / 2, code % 3 === 2 ? 44 : 30, code % 3 === 2 ? '#1f7a3a' : 'rgba(150,50,40,0.6)', { font: 'sans-serif' });
            // The player's own, in blue pencil, small beside what the notebook knows.
            for (let q = 0; q < 6; q++) { const m = marks >> 2 * q & 3, known = Math.floor(n / 3 ** q) % 3; if (m) text(ctx, ['', '?', '✔', '✕'][m], (known ? 50 : 32) + q * 64, ch * (known ? 0.3 : 0.5), known ? 22 : 38, '#1d4fb8', { font: 'sans-serif' }); }
        }, { alpha: true, gloss: 0.05, emissive: 0.1 });
        return root;
    }
    let node;
    if (k === 'line') {
        const picked = b === '1', answer = b === '2', person = n < 6, hex = c === '1' ? f.ownerHex(n + 1) : GREY;
        node = slab(f, `manor-line-${n}-${b}-${person ? hex : ''}`, { w: 3.45, d: ROW * 0.86, h: picked || answer ? 0.12 : 0.02, body: picked ? '#f0c24a' : answer ? '#2f9a5a' : '#efe4c6', res: 105, draw: (ctx, cw, ch) => {
            ctx.fillStyle = picked ? '#f0c24a' : answer ? '#2f9a5a' : '#efe4c6'; ctx.fillRect(0, 0, cw, ch);
            if (person) { ctx.fillStyle = hex; ctx.beginPath(); ctx.arc(ch * 0.5, ch / 2, ch * 0.4, 0, 7); ctx.fill(); }
            text(ctx, ICON[n], ch * 0.5, ch * 0.54, ch * (person ? 0.46 : 0.66), '#000', { font: 'sans-serif' }); text(ctx, NAMES[n], ch * 1.1, ch * 0.54, ch * 0.56, answer ? '#fff' : '#2a1c12', { align: 'left' });
        } });
    } else if (k === 'head') {
        const hex = f.ownerHex(owner), out = b === '1';
        node = slab(f, `manor-head-${hex}-${n}-${b}`, { w: 0.56, d: 0.56, h: 0.08, body: hex, res: 130, draw: (ctx, cw, ch) => { ctx.fillStyle = hex; ctx.fillRect(0, 0, cw, ch); text(ctx, out ? '✕' : `${n}`, cw / 2, ch * 0.54, ch * 0.7, '#fff', out ? { font: 'sans-serif' } : {}); } });
    } else if (k === 'die') {
        node = slab(f, `manor-die-${n}`, { w: 0.64, d: 0.64, h: 0.42, body: '#f4f0e6', res: 130, draw: (ctx, cw, ch) => { ctx.fillStyle = '#f4f0e6'; ctx.fillRect(0, 0, cw, ch); ctx.fillStyle = '#5a2a1c'; PIPS[n].forEach(([x, z]) => { ctx.beginPath(); ctx.arc(cw / 2 + x * cw * 0.25, ch / 2 + z * ch * 0.25, cw * 0.1, 0, 7); ctx.fill(); }); } });
    } else {
        const w = +b, tint = n < 6 ? '#7d4a5c' : n < 12 ? '#3f6377' : '#5b6e3e';
        node = slab(f, `manor-card-${n}-${b}`, { w, d: w * 1.48, h: 0.05, body: '#f2ead2', res: 150 / w, draw: (ctx, cw, ch) => {
            ctx.fillStyle = '#f2ead2'; ctx.fillRect(0, 0, cw, ch); ctx.fillStyle = tint; roundRect(ctx, 7, 7, cw - 14, ch * 0.68, 10); ctx.fill();
            ctx.fillStyle = 'rgba(255,255,255,0.8)'; ctx.beginPath(); ctx.arc(cw / 2, ch * 0.36, cw * 0.35, 0, 7); ctx.fill(); text(ctx, ICON[n], cw / 2, ch * 0.375, cw * 0.44, '#000', { font: 'sans-serif' });
            const words = NAMES[n].split(' '); words.forEach((t, j) => text(ctx, t, cw / 2, ch * (words.length > 1 ? 0.8 + j * 0.115 : 0.86), Math.min(cw * 0.17, cw * 1.55 / t.length)));
        } });
    }
    node.parent = root;
    return root;
}

export default {
    build, piece, seats: true,
    variant(s, i) {
        const w = where(i), n = s.counts[i] ?? 0;
        if (!w || !n && w.kind !== 'head') return 'none';
        switch (w.kind) {
            case 'person': return `person|${n - 1}|${w.k}`;
            case 'die': return `die|${n}`;
            case 'open': return `card|${n - 1}|1.2`;
            case 'line': return `line|${w.k}|${[0, 1, 2].some(j => s.counts[FOUND + j] === w.k + 1) ? 2 : [0, 1, 2].some(j => s.counts[PICK + j] === w.k + 1) || s.counts[MARKING] === w.k + 2 ? 1 : 0}|${w.k < (s.players ?? 2) ? 1 : 0}`;
            case 'head': return `head|${n}|${s.counts[i + 1] ?? 0}`;
            case 'card': return mine(w, s) ? `card|${n - 1}|1.2` : 'none';
            case 'note': { const m = mine(w, s) ? s.counts[markCell(w.seat, w.k)] ?? 0 : 0; return mine(w, s) && (n > 1 || m) ? `note|${n - 1}|${m}` : 'none'; }
            case 'shown': return mine(w, s) ? `card|${n - 1}|0.95` : 'none';
            default: return 'none';
        }
    },
    sync(r, s, next) {
        const changed = swapPieces(r, next).filter(([, , now]) => now && now.variant !== 'none');
        // People walk from where they stood.
        for (const [i, was, now] of changed) {
            if (where(i)?.kind !== 'person' || !was || was.variant === 'none') continue;
            const [ox, oz] = stand(+was.variant.split('|')[1], where(i).k), [x, z] = stand(+now.variant.split('|')[1], where(i).k), end = r.cellPos(i).clone();
            hop(r, now.node, end.add(new r.B.Vector3(ox - x, 0, oz - z)), end, { height: 0.5 });
        }
        flyIn(r, changed.filter(([i]) => ['die', 'shown'].includes(where(i)?.kind)), v => v, { drop: 0.7, height: 0.5 });
        return true;
    },
    mark(r, i) {
        const w = where(i), room = w.kind === 'square' && SPOT.includes(w.k);
        if (w.kind === 'line') { // a dot at the end of the line, clear of the name
            const dot = r.B.MeshBuilder.CreateCylinder('manor-line', { diameter: 0.2, height: 0.03, tessellation: 24 }, r.scene);
            dot.position.copyFrom(r.cellPos(i)); dot.position.x = column(0) - 0.42; dot.position.y += 0.05;
            r.addMarker(dot, r.colours.valid, 0.9, false);
            return;
        }
        r.ring(i, r.colours.valid, room ? 1.5 : w.kind === 'square' ? 0.42 : 1, room ? 0.09 : 0.05);
    },
};
