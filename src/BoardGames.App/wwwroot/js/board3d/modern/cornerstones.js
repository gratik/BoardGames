// Cornerstones: a paved garden, coloured shapes of one to five squares, and the shapes left beside it.
import { startBoard, speckle, slab, plate, swapPieces, hop } from './kit.js';
import { mixHex } from '../materials.js';

const N = 24, TRAY = 20, POINTS = 21, HAND = 22 * N + 1;
/** The shapes, as CornerstonesRules.Drawn. */
const SHAPES = ['#', '##', '###', '##/#.', '####', '###/#..', '###/.#.', '##/##', '##./.##', '#####', '####/#...', '####/.#..', '###/##.', '###/#.#',
    '##../.###', '###/#../#..', '###/.#./.#.', '##./.#./.##', '#../##./.##', '.#./###/.#.', '.##/##./.#.'];

/** A shape's squares as [row, column] from its middle square, turned as CornerstonesRules.Turnings. */
function squaresOf(shape, turning) {
    const sq = [];
    SHAPES[shape].split('/').forEach((row, r) => [...row].forEach((ch, c) => { if (ch === '#') sq.push([r, c]); }));
    const mr = sq.reduce((a, s) => a + s[0], 0) / sq.length, mc = sq.reduce((a, s) => a + s[1], 0) / sq.length;
    const off = s => (s[0] - mr) ** 2 + (s[1] - mc) ** 2;
    const mid = sq.reduce((b, s) => off(s) < off(b) - 1e-9 ? s : b);
    return sq.map(([r0, c0]) => {
        let r = r0 - mid[0], c = c0 - mid[1];
        if (turning >= 4) c = -c;
        for (let k = 0; k < turning % 4; k++) [r, c] = [c, -r];
        return [r, c];
    });
}

const garden = state => state.variant === 0 && (state.players ?? 2) <= 2 ? 14 : 20;
const W = 10; // the garden is always this wide; its squares are 10/14 or 10/20 across
const colourOf = (f, owner, shade) => shade === 3 ? '#9c968a' : shade === 2 ? mixHex(f.ownerHex(owner), '#ffffff', 0.5) : f.ownerHex(owner);

function build(B, scene, mats, state) {
    const n = garden(state), s = W / n;
    const board = startBoard(B, scene, mats, {
        name: `cornerstones-${n}`, w: 17.4, d: W + 0.6, res: 80, wood: ['#7b5a3a', '#4a3220', 51], thick: 0.3, beta: 0.55,
        draw: (ctx, px, res) => {
            speckle(ctx, 17.4 * res, (W + 0.6) * res, '#b99b72');
            const [x0, y0] = px(-W / 2, W / 2);
            ctx.fillStyle = '#e6e0d2'; ctx.fillRect(x0, y0, W * res, W * res);
            for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
                const x = x0 + c * s * res, y = y0 + r * s * res, q = s * res;
                ctx.fillStyle = ['#ded7c6', '#e4deCF', '#d8d1bf'][(r * 7 + c * 5) % 3]; ctx.fillRect(x + 2, y + 2, q - 4, q - 4);
                ctx.strokeStyle = '#b4ab97'; ctx.lineWidth = 2; ctx.strokeRect(x, y, q, q);
            }
            // Where each colour starts.
            for (const [r, c] of n === 14 ? [[9, 4], [4, 9]] : [[19, 0], [0, 0], [0, 19], [19, 19]]) {
                ctx.fillStyle = '#7a6f58'; ctx.beginPath(); ctx.arc(x0 + (c + 0.5) * s * res, y0 + (r + 0.5) * s * res, s * res * 0.22, 0, 7); ctx.fill();
            }
        },
    });
    board.scale = s;
    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) board.spot(r * N + c, (c + 0.5) * s - W / 2, W / 2 - (r + 0.5) * s, s * 0.98);
    // The shapes to pick from, three across on the right, small ones first.
    for (let k = 0; k < SHAPES.length; k++) board.spot(TRAY * N + k, 5.85 + (k % 3) * 1.15, 4.35 - Math.floor(k / 3) * 1.45, 1.08, 1.38);
    for (let p = 0; p < (state.players ?? 2); p++) board.spot(POINTS * N + p, -6.85, 4.2 - p * 1.1, 1.9, 0.9);
    board.spot(HAND, -6.85, -3.4, 2.9, 2.9);
    return board;
}

/** Squares joined into one shape: a bevelled box each, with bridges to the squares beside it. */
function blocks(f, root, squares, size, hex, dot = false) {
    const B = f.B, mat = f.mats.plastic(hex, { gloss: 0.6 }), h = Math.min(0.2, size * 0.45);
    const has = (r, c) => squares.some(q => q[0] === r && q[1] === c);
    for (const [r, c] of squares) {
        const x = c * size, z = -r * size;
        const box = B.MeshBuilder.CreateBox('stone', { width: size * 0.9, height: h, depth: size * 0.9 }, f.scene);
        box.position.set(x, h / 2, z); box.material = mat; box.parent = root;
        for (const [dr, dc] of [[0, 1], [1, 0]]) if (has(r + dr, c + dc)) {
            const b = B.MeshBuilder.CreateBox('join', { width: dc ? size * 0.2 : size * 0.84, height: h * 0.9, depth: dr ? size * 0.2 : size * 0.84 }, f.scene);
            b.position.set(x + dc * size / 2, h * 0.45, z - dr * size / 2); b.material = mat; b.parent = root;
        }
        if (dot && r === 0 && c === 0) {
            const d = B.MeshBuilder.CreateCylinder('middle', { diameter: size * 0.36, height: 0.02 }, f.scene);
            d.position.set(x, h + 0.01, z); d.material = f.mats.plastic('#ffffff', { emissive: 0.4 }); d.parent = root;
        }
    }
}

function piece(f, kind, owner, variant) {
    const [k, a, b, c, d] = variant.split('|');
    if (k === 'p') return plate(f, owner, a, 'points', { w: 1.9, d: 0.9 });
    const root = f.root(`stones-${variant}`), hex = colourOf(f, owner, +a);
    if (k === 's') { // one square of a shape in the garden, joined to its neighbours (a bit each: right, down)
        const size = +c, mask = +b, B = f.B, mat = f.mats.plastic(hex, { gloss: 0.6 }), h = size * 0.42;
        const box = B.MeshBuilder.CreateBox('stone', { width: size * 0.92, height: h, depth: size * 0.92 }, f.scene);
        box.position.y = h / 2; box.material = mat; box.parent = root;
        [[1, 1, 0], [2, 0, -1]].forEach(([bit, dx, dz]) => {
            if (!(mask & bit)) return;
            const j = B.MeshBuilder.CreateBox('join', { width: dx ? size * 0.16 : size * 0.86, height: h * 0.92, depth: dz ? size * 0.16 : size * 0.86 }, f.scene);
            j.position.set(dx * size / 2, h * 0.46, dz * size / 2); j.material = mat; j.parent = root;
        });
        return root;
    }
    // A shape in the tray, centred in its place; or in hand, as it is turned, its middle marked.
    const squares = squaresOf(+b, k === 'h' ? +c : 0), size = k === 'h' ? 0.52 : 0.25;
    const inner = f.root('inner'); inner.parent = root;
    blocks(f, inner, squares, size, hex, k === 'h');
    const rs = squares.map(q => q[0]), cs = squares.map(q => q[1]);
    inner.position.set(-(Math.min(...cs) + Math.max(...cs)) / 2 * size, 0, (Math.min(...rs) + Math.max(...rs)) / 2 * size);
    if (k === 't' && d === '1') inner.scaling.setAll(0.01); // picked up: its place in the tray is empty
    return root;
}

function variant(state, i) {
    const n = state.counts[i] ?? 0, row = Math.floor(i / N), col = i % N;
    if (row === POINTS) return `p|${n}`;
    const shade = n % 10, shape = Math.floor(n / 10) - 1, hand = (state.counts[HAND] ?? 0) - 1;
    if (row === TRAY) return `t|${shade}|${shape}|0|${shape === hand ? 1 : 0}`;
    if (i === HAND) {
        const tray = state.counts[TRAY * N + hand] ?? 1;
        return `h|${tray % 10}|${hand}|${state.counts[HAND + 1] ?? 0}`;
    }
    const same = j => state.counts[j] === n && state.owners[j] === state.owners[i];
    return `s|${shade}|${(col < 19 && same(i + 1) ? 1 : 0) + (same(i + N) ? 2 : 0)}|${(W / garden(state)).toFixed(4)}`;
}

/** Placed shapes drop in together; the tray and the shape in hand just change. */
function sync(r, state, next) {
    let placed = false;
    for (const [i, was, now] of swapPieces(r, next)) {
        if (!now || i % N >= 20 || i >= TRAY * N || was) continue;
        const end = r.cellPos(i);
        hop(r, now.node, end.add(new r.B.Vector3(0, 1.1, 0)), end, { height: 0, sound: placed ? null : 'land' });
        placed = true;
    }
    return true;
}

export default {
    build, piece, variant, sync,
    mark(r, i) {
        if (i >= TRAY * N) {
            if (i !== HAND) { const m = r.dot(i, r.colours.valid, 0.16, 0.7); m.position.z -= 0.58; }
            return;
        }
        r.dot(i, r.colours.valid, r.board.scale * 0.42, 0.75);
    },
};
