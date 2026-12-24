// Chess's older relatives: Shatranj, Makruk (and Ouk Chatrang), Senterej, Shatar and Sittuyin.
// Unchequered boards ruled with lines, as they were, and pieces turned or carved in each country's manner.

import { drawWoodGrain, drawNoise } from './materials.js';

const STYLES = {
    Shatranj: { edge: ['shatranj-edge', '#6b3a1e', '#371a0a', 1201], cloth: '#b98a4e', weave: 0.05, line: '#4a1d12', wide: 5, labels: false },
    Makruk: { edge: ['makruk-edge', '#7a4a26', '#4a2a12', 1203], wood: ['#a86f3c', '#74451f', 1204], line: 'rgba(250, 226, 176, 0.9)', wide: 4 },
    // Ethiopian boards were often a red cloth with strips of black or blue sewn on.
    Senterej: { edge: ['senterej-edge', '#3b2314', '#1c0e06', 1205], cloth: '#a52a22', weave: 0.07, line: '#14203e', wide: 13 },
    Shatar: { edge: ['shatar-edge', '#5c3a1c', '#2e1a0a', 1207], checker: ['#e6cf9c', '#3f7f8f'], line: '#5c3a1c', wide: 3 },
    Sittuyin: { edge: ['sittuyin-edge', '#5a1f14', '#2c0c06', 1209], wood: ['#c08a4a', '#8a5a26', 1210], line: '#4a160c', wide: 5, diagonals: true },
};

/** As SittuyinRules: rows 1–8 of a 10×10 grid are the board, rows 0 and 9 the pieces still to place. */
const isSittuyin = state => state.game === 'Sittuyin';

export function buildHeritageBoard(B, scene, mats, state) {
    const style = STYLES[state.game];
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = 8, W = n + 0.8, res = 100, o = 0.4 * res;
    const edge = mats.wood(...style.edge, 0.4);
    const slab = B.MeshBuilder.CreateBox('heritage-slab', { width: W, height: 0.34, depth: W }, scene);
    slab.position.y = -0.17; slab.material = edge; slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('heritage-top', { width: W - 0.12, height: W - 0.12 }, scene);
    top.position.y = 0.001;
    const px = Math.round((W - 0.12) * res), m = o - 6;
    top.material = mats.canvas(`heritage-${state.game}`, px, px, (ctx, w) => {
        if (style.cloth) { drawNoise(ctx, w, style.cloth, '#1a0c06', 1231, 12000, style.weave); }
        else if (style.wood) drawWoodGrain(ctx, w, ...style.wood, 140);
        else {
            for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) { ctx.fillStyle = style.checker[(r + c) % 2]; ctx.fillRect(m + c * res, m + r * res, res, res); }
            ctx.strokeStyle = style.checker[1]; ctx.lineWidth = 12; ctx.strokeRect(12, 12, w - 24, w - 24);
        }
        ctx.strokeStyle = style.line; ctx.lineWidth = style.wide; ctx.lineCap = 'round';
        for (let k = 0; k <= n; k++) {
            ctx.beginPath(); ctx.moveTo(m + k * res, m); ctx.lineTo(m + k * res, m + n * res); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(m, m + k * res); ctx.lineTo(m + n * res, m + k * res); ctx.stroke();
        }
        if (style.diagonals) {
            ctx.lineWidth = 3;
            for (const [a, b] of [[0, n], [n, 0]]) { ctx.beginPath(); ctx.moveTo(m + a * res, m); ctx.lineTo(m + b * res, m + n * res); ctx.stroke(); }
        }
        if (state.game === 'Shatranj') {
            // The small crosses that marked old boards' middle and corner squares.
            ctx.lineWidth = 3;
            for (const [r, c] of [[0, 0], [0, 7], [7, 0], [7, 7], [3, 3], [3, 4], [4, 3], [4, 4]]) {
                const x = m + (c + 0.5) * res, y = m + (r + 0.5) * res;
                ctx.beginPath(); ctx.moveTo(x - 14, y - 14); ctx.lineTo(x + 14, y + 14); ctx.moveTo(x + 14, y - 14); ctx.lineTo(x - 14, y + 14); ctx.stroke();
            }
        }
    }, { gloss: style.cloth ? 0.04 : 0.35 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    const add = (index, x, z) => {
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${index}`, { width: 0.98, height: 0.1, depth: 0.98 }, scene);
        pick.position.copyFrom(pos); pick.isVisible = false; pick.metadata = { cell: index }; pick.parent = root;
        cells.set(index, { pos, pick });
    };
    const grid = isSittuyin(state) ? 10 : 8;
    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) add((grid === 10 ? r + 1 : r) * grid + c, c - 3.5, 3.5 - r);
    if (grid === 10) {
        for (const [row, z] of [[0, 5.15], [9, -5.15]]) {
            const shelf = B.MeshBuilder.CreateBox('sittuyin-shelf', { width: W, height: 0.2, depth: 1.1 }, scene);
            shelf.position.set(0, -0.11, z); shelf.material = edge; shelf.receiveShadows = true; shelf.isPickable = false; shelf.parent = root;
            for (let c = 0; c < n; c++) add(row * 10 + c, c - 3.5, z);
        }
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.012 };
}

const PAIRS = {
    Shatranj: [['ivory', '#efe2c4', '#cdb890', 11], ['madder', '#8f2f22', '#5a1810', 1213]],
    Makruk: [['makruk-pale', '#ead2a2', '#c4a26a', 1215], ['makruk-dark', '#4a2a18', '#22100a', 1217]],
    Senterej: [['ivory', '#efe2c4', '#cdb890', 11], ['horn', '#2c241e', '#120d0a', 1219]],
    Shatar: [['shatar-pale', '#ecd9ae', '#c8a76c', 1221], ['shatar-red', '#8a3420', '#54190c', 1223]],
    Sittuyin: [['sittuyin-red', '#a8281c', '#6a120a', 1225], ['sittuyin-black', '#2a211c', '#0f0a08', 1227]],
};

/** One piece. X (owner 1) looks up the board, O down it. */
export function heritagePiece(f, game, piece, owner) {
    const B = f.B, s = f.scene;
    const [name, base, grain, seed] = PAIRS[game][owner === 1 ? 0 : 1];
    const mat = f.mats.wood(name, base, grain, seed, 0.55);
    if (game === 'Shatar') return shatarPiece(f, piece, owner, mat);
    const root = f.root(`${game}-${piece}-${owner}`);
    const turned = (id, profile) => f.lathe(`${game}-${id}`, profile, mat, root);
    const put = (mesh, x, y, z) => { mesh.position.set(x, y, z); mesh.material = mat; mesh.parent = root; return mesh; };
    const ball = (d, x, y, z) => put(B.MeshBuilder.CreateSphere('knob', { diameter: d, segments: 16 }, s), x, y, z);
    const face = owner === 1 ? 1 : -1;

    if (game === 'Shatranj' || game === 'Senterej') {
        // The abstract sets of the Islamic world: domes and thrones, told apart by a few cuts and knobs.
        const dome = (r, h) => turned('dome', [[0, 0], [r, 0], [r * 1.04, 0.05], [r, 0.1], [r * 0.96, h * 0.55], [r * 0.78, h * 0.82], [r * 0.4, h * 0.97], [0, h]]);
        switch (piece) {
            case 'Pawn': dome(0.2, 0.38); ball(0.09, 0, 0.4, 0); break;
            case 'King': case 'Queen': {
                const k = piece === 'King' ? 1 : 0.76;
                turned('throne', [[0, 0], [0.36 * k, 0], [0.37 * k, 0.06], [0.33 * k, 0.12], [0.3 * k, 0.42 * k], [0.34 * k, 0.5 * k], [0.34 * k, 0.6 * k], [0.24 * k, 0.66 * k], [0.12 * k, 0.72 * k], [0, 0.74 * k]]);
                ball(0.2 * k, 0, 0.8 * k, 0);
                if (piece === 'King') ball(0.1, 0, 0.95, 0);
                break;
            }
            case 'Elephant': dome(0.3, 0.56); for (const x of [-0.1, 0.1]) ball(0.14, x, 0.52, 0.16 * face); break;
            case 'Knight': {
                dome(0.29, 0.56);
                const beak = put(B.MeshBuilder.CreateCylinder('beak', { diameterTop: 0.05, diameterBottom: 0.2, height: 0.3, tessellation: 16 }, s), 0, 0.5, 0.2 * face);
                beak.rotation.x = 1.15 * face;
                break;
            }
            case 'Rook': {
                put(B.MeshBuilder.CreateBox('rukh', { width: 0.6, height: 0.42, depth: 0.32 }, s), 0, 0.21, 0);
                // The V cut in its top, made of two leaning horns.
                for (const x of [-1, 1]) { const horn = put(B.MeshBuilder.CreateBox('horn', { width: 0.2, height: 0.28, depth: 0.32 }, s), 0.2 * x, 0.5, 0); horn.rotation.z = -0.35 * x; }
                break;
            }
        }
        root.scaling.setAll(game === 'Senterej' ? 1.02 : 1);
        return root;
    }

    // Thai, Khmer and Burmese sets: ringed stupas, a horse, boats, and cowries for pawns.
    const stupa = (r, h) => turned('stupa', [[0, 0], [r, 0], [r * 1.05, h * 0.06], [r, h * 0.12], [r * 0.82, h * 0.16], [r * 0.9, h * 0.22], [r * 0.78, h * 0.3],
        [r * 0.62, h * 0.36], [r * 0.7, h * 0.42], [r * 0.5, h * 0.56], [r * 0.3, h * 0.72], [r * 0.12, h * 0.9], [0, h]]);
    switch (piece) {
        case 'King': stupa(0.36, 0.98); break;
        case 'Queen': stupa(0.27, 0.56); break;
        case 'Elephant':
            stupa(0.31, 0.76);
            if (game === 'Sittuyin') {
                const trunk = put(B.MeshBuilder.CreateTorus('trunk', { diameter: 0.26, thickness: 0.08, tessellation: 24 }, s), 0, 0.36, 0.26 * face);
                trunk.rotation.z = Math.PI / 2;
            }
            break;
        case 'Knight': f.chessBody('Knight', root, mat, owner); break;
        case 'Rook':
            turned('boat', [[0, 0], [0.33, 0], [0.35, 0.05], [0.33, 0.1], [0.24, 0.15], [0.24, 0.27], [0.36, 0.33], [0.36, 0.41], [0.26, 0.46], [0.09, 0.49], [0, 0.49]]);
            break;
        default:
            if (game === 'Sittuyin') { turned('lord', [[0, 0], [0.22, 0], [0.23, 0.05], [0.15, 0.12], [0.13, 0.24], [0.2, 0.3], [0.12, 0.42], [0, 0.46]]); break; }
            const shell = ball(0.5, 0, 0.07, 0); shell.scaling.set(0.82, 0.5, 1);
            const slit = B.MeshBuilder.CreateBox('slit', { width: 0.05, height: 0.02, depth: 0.32 }, s);
            slit.position.set(0, 0.19, 0); slit.material = f.mats.plastic('#2a160c', { gloss: 0.1 }); slit.parent = root;
    }
    return root;
}

/** Mongolian sets are carved figures: a prince, a dog or lion for the bers, camels and carts. */
function shatarPiece(f, piece, owner, mat) {
    const B = f.B, s = f.scene, root = f.root(`shatar-${piece}-${owner}`), face = owner === 1 ? 1 : -1;
    const base = () => f.lathe('shatar-base', [[0, 0], [0.34, 0], [0.35, 0.05], [0.31, 0.12], [0, 0.12]], mat, root);
    const blob = (x, y, z, w, h, d) => {
        const m = B.MeshBuilder.CreateSphere('blob', { diameter: 1, segments: 16 }, s);
        m.scaling.set(w, h, d); m.position.set(x, y, z * face); m.material = mat; m.parent = root;
        return m;
    };
    switch (piece) {
        case 'Bishop': // a two-humped camel, lying down
            base(); blob(0, 0.25, 0, 0.3, 0.28, 0.6); blob(0, 0.44, -0.12, 0.17, 0.26, 0.17); blob(0, 0.44, 0.1, 0.17, 0.26, 0.17);
            blob(0, 0.42, 0.28, 0.13, 0.42, 0.13); blob(0, 0.62, 0.35, 0.14, 0.13, 0.24);
            break;
        case 'Queen': // the bers, a snow leopard sitting up
            base(); blob(0, 0.32, -0.06, 0.34, 0.46, 0.38); blob(0, 0.44, 0.08, 0.26, 0.4, 0.24); blob(0, 0.7, 0.12, 0.27, 0.25, 0.27);
            blob(0, 0.66, 0.25, 0.13, 0.1, 0.12); blob(-0.09, 0.82, 0.08, 0.08, 0.1, 0.06); blob(0.09, 0.82, 0.08, 0.08, 0.1, 0.06);
            break;
        case 'Rook': { // a cart: a box on two wheels
            const box = B.MeshBuilder.CreateBox('cart', { width: 0.36, height: 0.26, depth: 0.52 }, s);
            box.position.y = 0.36; box.material = mat; box.parent = root;
            blob(0, 0.5, 0, 0.34, 0.26, 0.5);
            for (const x of [-0.22, 0.22]) {
                const wheel = B.MeshBuilder.CreateCylinder('wheel', { diameter: 0.46, height: 0.07, tessellation: 32 }, s);
                wheel.rotation.z = Math.PI / 2; wheel.position.set(x, 0.23, 0); wheel.material = mat; wheel.parent = root;
            }
            break;
        }
        default: f.chessBody(piece, root, mat, owner);
    }
    return root;
}
