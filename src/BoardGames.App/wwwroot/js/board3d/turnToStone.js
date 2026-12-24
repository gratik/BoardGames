// Turn to Stone: the Gorgon sisters' round temple, its thieves and statues, and how a move plays out
// (the thief creeps, the sisters turn as many notches, whoever they stop at turns to stone).

import { ease } from './tween.js';
import { drawNoise, mixHex } from './materials.js';
import { COLOURS } from './palette.js';

const TAU = Math.PI * 2;

/** Same layout as TurnToStoneRules: cell = ring × 16 + spoke, ring 0 the doorways, ring 3 at the sisters' feet; state in row 4. */
export const STONE = (() => {
    const spokes = 16, notch = TAU / spokes;
    const radius = [5.2, 4.1, 3.05, 2.05];
    const ring = cell => Math.floor(cell / spokes), spoke = cell => cell % spokes;
    /** The way a spoke points: 0 is away from the camera, going clockwise from above (Babylon's rotation.y). */
    const angle = s => s * notch;
    const at = (r, a) => [Math.sin(a) * r, Math.cos(a) * r];
    return {
        spokes, notch, radius, ring, spoke, angle, at, floor: 64,
        sisters: 64, anticlockwise: 65, home: [67, 68, 73, 74], lastMoved: [69, 70, 75, 76],
        /** With three or four gangs: thieves waiting outside at first. */
        outside: 2,
        xz: cell => at(radius[ring(cell)], angle(spoke(cell))),
        /** How many spaces a move is, and so how many notches the sisters turn. */
        steps: (from, to) => {
            if (ring(from) !== ring(to)) return Math.abs(ring(from) - ring(to));
            const d = Math.abs(spoke(from) - spoke(to));
            return Math.min(d, spokes - d);
        },
        /** Hauls to win for two gangs, points for more. */
        target: (variant, players) => players > 2 ? (variant === 1 ? 3 : 5) : variant === 1 ? 2 : 3,
        marks: ['#ffd54a', '#ff9a3c', '#ff5f7e'],
        read: state => {
            const c = state.counts ?? [], g = c[64] ?? 0;
            return { awake: g > 0, gaze: g - 1, dir: c[65] === 1 ? -1 : 1, home: STONE.home.map(i => c[i] ?? 0) };
        },
    };
})();

const marble = mats => mats.canvas('tts-marble', 512, 512, (ctx, w) => {
    drawNoise(ctx, w, '#d9d3c6', '#a9a08e', 61, 5000, 0.16);
    ctx.strokeStyle = 'rgba(120, 112, 100, 0.25)'; ctx.lineWidth = 2;
    for (let k = 0; k < 9; k++) {
        ctx.beginPath(); ctx.moveTo(k * 60, 0);
        ctx.bezierCurveTo(k * 60 + 90, 150, k * 60 - 70, 330, k * 60 + 40, w); ctx.stroke();
    }
}, { gloss: 0.35 });
const statueStone = mats => mats.canvas('tts-stone', 256, 256, (ctx, w) => drawNoise(ctx, w, '#8f918f', '#5c5f60', 67, 5200, 0.3), { gloss: 0.06 });

/** A numeral on a coloured disc, for the floor and for the spaces a thief can go to. */
const numeral = (mats, k) => mats.canvas(`tts-n${k}`, 128, 128, (ctx, w) => {
    ctx.fillStyle = STONE.marks[k - 1];
    ctx.beginPath(); ctx.arc(w / 2, w / 2, w * 0.46, 0, TAU); ctx.fill();
    ctx.strokeStyle = '#2a1c10'; ctx.lineWidth = 7; ctx.stroke();
    ctx.fillStyle = '#2a1c10'; ctx.font = `bold ${w * 0.68}px Georgia, serif`;
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ctx.fillText(`${k}`, w / 2, w * 0.54);
}, { alpha: true, gloss: 0, emissive: 0.55 });

function drawFloor(ctx, w, W) {
    const px = v => v / W * w, c = w / 2, { radius, notch } = STONE;
    ctx.save(); ctx.beginPath(); ctx.arc(c, c, px(6.5), 0, TAU); ctx.clip();
    drawNoise(ctx, w, '#cfc6b4', '#a3967e', 71, 9000, 0.12);
    // Wedges of floor in two stones, ring by ring, with dark joints.
    const edges = [4.65, 3.58, 2.55, 1.52];
    const wedge = (r0, r1, s) => {
        const a = s * notch - Math.PI / 2;
        ctx.beginPath(); ctx.arc(c, c, px(r0), a - notch / 2, a + notch / 2); ctx.arc(c, c, px(r1), a + notch / 2, a - notch / 2, true); ctx.closePath();
    };
    const pale = ['#e6ddc9', '#d3c3a4'], deep = ['#a9b7a6', '#8ea291'];
    for (let r = 0; r < 3; r++) for (let s = 0; s < 16; s++) {
        wedge(edges[r], edges[r + 1], s);
        ctx.fillStyle = ((r + s) % 2 ? pale : deep)[r % 2]; ctx.globalAlpha = 0.8; ctx.fill(); ctx.globalAlpha = 1;
        ctx.strokeStyle = '#6b6250'; ctx.lineWidth = 3; ctx.stroke();
    }
    // Doorways: dark thresholds, outside the sisters' sight.
    for (let s = 0; s < 16; s++) {
        wedge(5.72, 4.72, s); ctx.fillStyle = '#4b4238'; ctx.fill(); ctx.strokeStyle = '#2c251d'; ctx.lineWidth = 5; ctx.stroke();
        ctx.fillStyle = '#d8c9a4'; ctx.font = `bold ${px(0.27)}px Georgia, serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        const [x, z] = STONE.at(5.55, s * notch);
        ctx.fillText(String.fromCharCode(65 + s), c + px(x), c - px(z));
    }
    // A Greek key round the rim.
    ctx.strokeStyle = '#7a4a2c'; ctx.lineWidth = px(0.035);
    for (const r of [5.8, 6.42]) { ctx.beginPath(); ctx.arc(c, c, px(r), 0, TAU); ctx.stroke(); }
    ctx.globalAlpha = 0.55;
    const n = 72;
    for (let k = 0; k < n; k++) {
        const p = (u, r) => { const a = (k + u) / n * TAU; return [c + Math.cos(a) * px(r), c + Math.sin(a) * px(r)]; };
        ctx.beginPath();
        [[0, 5.95], [0, 6.28], [0.75, 6.28], [0.75, 6.06], [0.4, 6.06], [0.4, 6.17]].forEach(([u, r], i) => ctx[i ? 'lineTo' : 'moveTo'](...p(u, r)));
        ctx.moveTo(...p(0, 5.95)); ctx.lineTo(...p(1, 5.95)); ctx.stroke();
    }
    ctx.globalAlpha = 1;
    // The dais.
    ctx.fillStyle = '#6a2f28'; ctx.beginPath(); ctx.arc(c, c, px(1.5), 0, TAU); ctx.fill();
    ctx.strokeStyle = '#d9b45a'; ctx.lineWidth = px(0.05); ctx.stroke();
    ctx.restore();
}

/** A drawstring sack of gold, standing at the origin. */
function goldSack(B, scene, mats, size = 1) {
    const root = new B.TransformNode('tts-sack', scene);
    const gold = mats.metal('#f2c230'), cloth = mats.plastic('#c89a4e', { gloss: 0.15 });
    const bag = B.MeshBuilder.CreateSphere('bag', { diameterX: 0.34 * size, diameterZ: 0.34 * size, diameterY: 0.3 * size, segments: 12 }, scene);
    bag.position.y = 0.14 * size; bag.material = cloth; bag.parent = root;
    for (let k = 0; k < 6; k++) {
        const coin = B.MeshBuilder.CreateCylinder('coin', { diameter: 0.13 * size, height: 0.03 * size, tessellation: 14 }, scene);
        coin.position.set(Math.sin(k * 1.05) * 0.08 * size, (0.28 + (k % 3) * 0.022) * size, Math.cos(k * 1.05) * 0.08 * size);
        coin.rotation.set(k * 0.5, k, 0.4); coin.material = gold; coin.parent = root;
    }
    return root;
}

/** One sister, facing +z, with a head of snakes. */
function sister(B, scene, mats, robeHex) {
    const root = new B.TransformNode('tts-sister', scene);
    const add = (m, mat, parent = root) => { m.material = mat; m.parent = parent; m.isPickable = false; return m; };
    const skin = mats.plastic('#8fae7e', { gloss: 0.35 }), robe = mats.plastic(robeHex, { gloss: 0.2 }), gold = mats.metal('#d9a93a');
    const shape = [[0, 0], [0.43, 0], [0.36, 0.25], [0.25, 0.62], [0.2, 0.86], [0.27, 1.12], [0.22, 1.26], [0.09, 1.32], [0.08, 1.42], [0, 1.42]].map(([r, y]) => new B.Vector3(r, y, 0));
    add(B.MeshBuilder.CreateLathe('robe', { shape, tessellation: 28, sideOrientation: B.Mesh.DOUBLESIDE }, scene), robe);
    const belt = add(B.MeshBuilder.CreateTorus('belt', { diameter: 0.42, thickness: 0.05, tessellation: 28 }, scene), gold);
    belt.position.y = 0.86;
    const head = add(B.MeshBuilder.CreateSphere('head', { diameterX: 0.36, diameterY: 0.42, diameterZ: 0.36, segments: 16 }, scene), skin);
    head.position.y = 1.58;
    // Arms reaching out along the line she watches.
    for (const side of [-1, 1]) {
        const arm = add(B.MeshBuilder.CreateTube('arm', { path: [[0.22, 1.16, 0], [0.34, 1.0, 0.16], [0.24, 1.02, 0.42]].map(([x, y, z]) => new B.Vector3(x * side, y, z)), radius: 0.05, tessellation: 8, cap: B.Mesh.CAP_ALL }, scene), skin);
        arm.position.y = 0;
        const eye = add(B.MeshBuilder.CreateSphere('eye', { diameter: 0.085, segments: 8 }, scene), mats.glow('#d8ff4a', 1));
        eye.position.set(0.08 * side, 1.62, 0.155);
        eye.metadata = { eye: true };
    }
    const mouth = add(B.MeshBuilder.CreateBox('mouth', { width: 0.12, height: 0.025, depth: 0.03 }, scene), mats.plastic('#401a1a'));
    mouth.position.set(0, 1.48, 0.165);
    // Snakes for hair: they sway (wiggleSnakes).
    const snakes = [];
    const greens = ['#3f7a3a', '#5b9a3c', '#2f6350'];
    for (let k = 0; k < 11; k++) {
        const a = (k / 11) * TAU + 0.3, up = k % 2 ? 0.34 : 0.2, out = k % 2 ? 0.24 : 0.36;
        if (Math.cos(a) > 0.75) continue; // keep her face clear
        const hair = new B.TransformNode('snake', scene);
        hair.parent = root; hair.position.y = 1.68;
        const p = [[0.1, 0.02], [0.2, 0.12 + up * 0.3], [out * 0.8, up], [out * 1.15, up * 0.95], [out * 1.35, up * 1.25]];
        const path = p.map(([r, y], j) => { const b = a + Math.sin(j * 1.7) * 0.25; return new B.Vector3(Math.sin(b) * r, y, Math.cos(b) * r); });
        const mat = mats.plastic(greens[k % 3], { gloss: 0.6 });
        add(B.MeshBuilder.CreateTube('snake-body', { path: B.Curve3.CreateCatmullRomSpline(path, 5).getPoints(), radiusFunction: (_i, d) => 0.05 - d * 0.02, tessellation: 7 }, scene), mat, hair);
        const tip = add(B.MeshBuilder.CreateSphere('snake-head', { diameterX: 0.09, diameterY: 0.07, diameterZ: 0.12, segments: 8 }, scene), mat, hair);
        tip.position.copyFrom(path[path.length - 1]); tip.rotation.y = a;
        snakes.push(hair);
    }
    return { root, snakes };
}

export function buildTurnToStone(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const still = (m, mat, parent = root) => { if (mat) m.material = mat; m.parent = parent; m.isPickable = false; m.receiveShadows = true; return m; };
    const stone = marble(mats);
    const casters = [];

    // Two round steps, and the floor painted on top.
    for (const [d, h, y] of [[13.1, 0.3, -0.15], [13.9, 0.3, -0.45]]) still(B.MeshBuilder.CreateCylinder('tts-step', { diameter: d, height: h, tessellation: 72 }, scene), stone).position.y = y;
    const W = 13.1;
    const top = still(B.MeshBuilder.CreateGround('tts-floor', { width: W, height: W }, scene), mats.canvas('tts-floor', 2048, 2048, (ctx, w) => drawFloor(ctx, w, W), { alpha: true, gloss: 0.3 }));
    top.position.y = 0.004;
    top.alphaIndex = 0; // its corners are clear, so it sorts with the lights and numbers on it: draw it first

    // Short columns between the doorways.
    for (let s = 0; s < 16; s++) {
        const [x, z] = STONE.at(5.2, (s + 0.5) * STONE.notch);
        const base = still(B.MeshBuilder.CreateBox('tts-plinth', { width: 0.44, height: 0.09, depth: 0.44 }, scene), stone);
        const shaft = still(B.MeshBuilder.CreateCylinder('tts-shaft', { diameterBottom: 0.33, diameterTop: 0.27, height: 0.72, tessellation: 12 }, scene), stone);
        const cap = still(B.MeshBuilder.CreateBox('tts-cap', { width: 0.42, height: 0.1, depth: 0.42 }, scene), stone);
        for (const [m, y] of [[base, 0.045], [shaft, 0.44], [cap, 0.84]]) { m.position.set(x, y, z); m.rotation.y = (s + 0.5) * STONE.notch; casters.push(m); }
    }

    // The dais and the hoard round the sisters' feet.
    const dais = still(B.MeshBuilder.CreateCylinder('tts-dais', { diameterBottom: 1.9, diameterTop: 1.7, height: 0.24, tessellation: 40 }, scene), stone);
    dais.position.y = 0.12;
    const gold = mats.metal('#f2c230');
    const coin = still(B.MeshBuilder.CreateCylinder('tts-coin', { diameter: 0.17, height: 0.035, tessellation: 16 }, scene), gold);
    coin.position.set(1.15, 0.03, 0);
    for (let k = 0; k < 110; k++) {
        const c = coin.createInstance(`tts-coin-${k}`);
        const a = k * 2.399, r = 0.98 + ((k * 37) % 100) / 100 * 0.4, [x, z] = STONE.at(r, a);
        c.position.set(x, 0.03 + (1.4 - r) * 0.28 * ((k * 53) % 10) / 10, z);
        c.rotation.set(((k * 29) % 10 - 5) * 0.05, a, ((k * 17) % 10 - 5) * 0.05);
        c.parent = root; c.isPickable = false;
    }
    [['#c2263f', 0.6], ['#2a78c8', 2.3], ['#29a36a', 3.7], ['#9a4fd0', 5.2]].forEach(([hex, a]) => {
        const gem = still(B.MeshBuilder.CreatePolyhedron('tts-gem', { type: 1, size: 0.075 }, scene), mats.glass(hex));
        const [x, z] = STONE.at(1.18, a);
        gem.position.set(x, 0.17, z); gem.rotation.set(a, a * 2, 0);
    });

    // The sisters, back to back on one turning block, and what they see: a strip of light each.
    const sisters = new B.TransformNode('tts-sisters', scene);
    sisters.parent = root; sisters.position.y = 0.24;
    const snakes = [], eyes = [], beams = [];
    ['#5a2f6e', '#23566b'].forEach((robe, k) => {
        const s = sister(B, scene, mats, robe);
        s.root.parent = sisters; s.root.rotation.y = k * Math.PI; s.root.scaling.setAll(0.88);
        s.root.position.z = k ? -0.27 : 0.27;
        s.root.getChildMeshes().forEach(m => { casters.push(m); if (m.metadata?.eye) { eyes.push(m); m.metadata = { glow: new B.Color4(0.8, 1, 0.25, 1) }; } });
        s.root.getChildMeshes().forEach(m => { m.unframed = true; }); // tall, but in the middle: the camera needn't make room
        snakes.push(...s.snakes);
        const beam = B.MeshBuilder.CreateGround('tts-beam', { width: 0.62, height: 1 }, scene);
        beam.material = mats.glow('#c8ff5a', 0.42); beam.isPickable = false; beam.parent = sisters;
        beam.position.y = -0.24 + 0.02;
        beam.metadata = { side: k ? -1 : 1 };
        beams.push(beam);
    });

    // Where they will look after a move of 1, 2 or 3 spaces: a tinted line and a number at the rim.
    const marks = [];
    for (let k = 1; k <= 3; k++) for (let half = 0; half < 2; half++) {
        const node = new B.TransformNode('tts-mark', scene);
        node.parent = root;
        const line = still(B.MeshBuilder.CreateGround('tts-mark-line', { width: 0.16, height: 3.1 }, scene), mats.glow(STONE.marks[k - 1], 0.5), node);
        line.position.set(0, 0.012, 3.1);
        const disc = still(B.MeshBuilder.CreateGround('tts-mark-n', { width: 0.78, height: 0.78 }, scene), numeral(mats, k), node);
        disc.position.set(0, 0.02, 6.1);
        marks.push({ node, disc, k, half });
    }
    // A preview of where they will look, while a space is pointed at.
    const preview = [0, 1].map(half => {
        const strip = still(B.MeshBuilder.CreateGround('tts-preview', { width: 0.62, height: 3.1 }, scene), mats.glow('#ffffff', 0.4));
        strip.position.y = 0.016; strip.setEnabled(false); strip.metadata = { half };
        return strip;
    });

    // Each gang's haul: a stand in a corner with a place for every sack it needs. Two gangs have the front
    // corners; more go round from the front left, with whoever is still waiting outside beside the stand.
    const players = state.players ?? 2, colours = state.colours?.length ? state.colours : [state.xColor, state.oColor];
    const target = STONE.target(state.variant, players), homes = [], waiting = [];
    const corners = players > 2 ? [[-5.7, -5.3], [-5.7, 5.3], [5.7, 5.3], [5.7, -5.3]] : [[-5.7, -5.3], [5.7, -5.3]];
    corners.slice(0, players).forEach(([x, cz], side) => {
        const hex = colours[side];
        const stand = still(B.MeshBuilder.CreateCylinder('tts-stand', { diameter: 1.9, height: 0.3, tessellation: 36 }, scene), stone);
        stand.position.set(x, -0.15, cz);
        const cloth = still(B.MeshBuilder.CreateCylinder('tts-cloth', { diameter: 1.62, height: 0.03, tessellation: 36 }, scene), mats.plastic(hex, { gloss: 0.15 }));
        cloth.position.set(x, 0.012, cz);
        const sacks = [];
        for (let k = 0; k < target; k++) {
            const a = k / target * TAU + (target === 2 ? Math.PI / 2 : 0), out = target > 3 ? 0.55 : 0.44, pos = new B.Vector3(x + Math.sin(a) * out, 0.03, cz + Math.cos(a) * out);
            const place = still(B.MeshBuilder.CreateTorus('tts-place', { diameter: 0.42, thickness: 0.035, tessellation: 24 }, scene), mats.plastic('#f3e7c8', { gloss: 0.2 }));
            place.position.copyFrom(pos);
            const sack = goldSack(B, scene, mats, target > 3 ? 1.1 : 1.35);
            sack.position.copyFrom(pos); sack.parent = root; sack.getChildMeshes().forEach(m => { m.isPickable = false; });
            sack.setEnabled(false);
            sacks.push(sack);
        }
        homes.push(sacks);
        const crew = [];
        for (let k = 0; players > 2 && k < STONE.outside; k++) {
            const thief = new B.TransformNode('tts-waiting', scene), cloak = mats.plastic(hex, { gloss: 0.25 });
            const body = still(B.MeshBuilder.CreateCylinder('tts-waiting-body', { diameterBottom: 0.46, diameterTop: 0.18, height: 0.46, tessellation: 18 }, scene), cloak, thief);
            const hood = still(B.MeshBuilder.CreateSphere('tts-waiting-hood', { diameter: 0.3, segments: 12 }, scene), cloak, thief);
            body.position.y = 0.23; hood.position.y = 0.54;
            thief.parent = root; thief.position.set(x + Math.sign(x) * (0.35 - k * 0.6), -0.3, cz + Math.sign(cz) * (1.1 + k * 0.12));
            crew.push(thief);
        }
        waiting.push(crew);
    });

    for (let cell = 0; cell < STONE.floor; cell++) {
        const [x, z] = STONE.xz(cell), r = STONE.radius[STONE.ring(cell)];
        const pos = new B.Vector3(x, 0.01, z);
        const pick = B.MeshBuilder.CreateBox(`tts-pick-${cell}`, { width: r * STONE.notch * 0.96, height: 0.06, depth: 1 }, scene);
        pick.position.copyFrom(pos); pick.rotation.y = STONE.angle(STONE.spoke(cell));
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos, pick });
    }
    const middle = B.MeshBuilder.CreateCylinder('tts-pick-sisters', { diameter: 1.7, height: 2.3, tessellation: 16 }, scene);
    middle.unframed = true;
    middle.position.y = 1.15; middle.isVisible = false; middle.metadata = { cell: STONE.sisters }; middle.parent = root;
    cells.set(STONE.sisters, { pos: new B.Vector3(0, 0.01, 0), pick: middle });

    return {
        root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.64 }, markerLift: 0.02, hoverSize: 0.7,
        temple: { sisters, snakes, eyes, beams, marks, preview, homes, waiting, casters },
    };
}

/** A cloaked thief on tiptoe (facing +z), with or without gold; the same thief in stone; a fallen pillar. */
export function turnToStonePiece(factory, piece, owner, variant) {
    const { B, scene, mats } = factory;
    const root = factory.root(`tts-${piece}-${owner}-${variant}`);
    const add = (m, mat) => { m.material = mat; m.parent = root; return m; };
    const petrified = piece === 'Statue', was = petrified ? parseInt(variant, 10) || 0 : owner;
    if (petrified && !was) {
        const stone = marble(mats);
        for (const [x, len, d, turn] of [[-0.18, 0.42, 0.36, 0.25], [0.24, 0.3, 0.34, -0.35]]) {
            const drum = add(B.MeshBuilder.CreateCylinder('drum', { diameter: d, height: len, tessellation: 12 }, scene), stone);
            drum.rotation.set(0, turn, Math.PI / 2); drum.position.set(x, d / 2, x * 0.3);
        }
        const cap = add(B.MeshBuilder.CreateBox('cap', { width: 0.42, height: 0.12, depth: 0.42 }, scene), stone);
        cap.position.set(0.02, 0.4, 0); cap.rotation.set(0.12, 0.5, 0.2);
        return root;
    }
    const hex = factory.ownerHex(was), rock = petrified ? statueStone(mats) : null;
    const cloak = rock ?? mats.plastic(hex, { gloss: 0.25 }), dark = rock ?? mats.plastic(mixHex(hex, '#000000', 0.55), { gloss: 0.15 });
    const hand = rock ?? mats.plastic('#e8b894', { gloss: 0.2 });
    factory.lathe('cloak', [[0, 0], [0.27, 0], [0.24, 0.14], [0.17, 0.36], [0.13, 0.46], [0, 0.48]], cloak, root, 24);
    const hood = add(B.MeshBuilder.CreateSphere('hood', { diameterX: 0.32, diameterY: 0.34, diameterZ: 0.32, segments: 14 }, scene), cloak);
    hood.position.set(0, 0.56, 0);
    const point = add(B.MeshBuilder.CreateCylinder('point', { diameterBottom: 0.2, diameterTop: 0.01, height: 0.22, tessellation: 14 }, scene), cloak);
    point.position.set(0, 0.72, -0.07); point.rotation.x = -0.55;
    const face = add(B.MeshBuilder.CreateSphere('face', { diameterX: 0.23, diameterY: 0.22, diameterZ: 0.12, segments: 12 }, scene), dark);
    face.position.set(0, 0.55, 0.125);
    for (const side of [-1, 1]) {
        const eye = add(B.MeshBuilder.CreateSphere('eye', { diameter: 0.07, segments: 8 }, scene), rock ?? mats.plastic('#ffffff', { gloss: 0.6, emissive: 0.5 }));
        eye.position.set(0.05 * side, 0.575, 0.18);
        if (!rock) {
            const pupil = add(B.MeshBuilder.CreateSphere('pupil', { diameter: 0.032, segments: 6 }, scene), mats.plastic('#111111'));
            pupil.position.set(0.05 * side, 0.572, 0.213);
        }
        // Creeping: hands forward. With gold: holding the sack up. In stone: thrown up in fright.
        const up = petrified || piece === 'King';
        const path = (up ? [[0.13, 0.4, 0], [0.24, 0.55, 0.04], [0.17, 0.76, 0.02]] : [[0.12, 0.38, 0.04], [0.2, 0.32, 0.14], [0.12, 0.36, 0.26]]).map(([x, y, z]) => new B.Vector3(x * side, y, z));
        add(B.MeshBuilder.CreateTube('arm', { path, radius: 0.042, tessellation: 7, cap: B.Mesh.CAP_ALL }, scene), cloak);
        const palm = add(B.MeshBuilder.CreateSphere('hand', { diameter: 0.095, segments: 8 }, scene), hand);
        palm.position.copyFrom(path[2]);
    }
    if (piece === 'King') {
        const sack = goldSack(B, scene, mats, 1.25);
        sack.position.y = 0.76; sack.parent = root;
    }
    if (petrified) {
        // A plinth ring in the gang's colour, so you can still tell whose he was.
        const band = add(B.MeshBuilder.CreateTorus('band', { diameter: 0.52, thickness: 0.045, tessellation: 28 }, scene), mats.plastic(mixHex(hex, '#777777', 0.35), { gloss: 0.1 }));
        band.position.y = 0.02;
    }
    return root;
}

/** BoardRenderer mixin. */
export const turnToStoneMethods = {
    /** Thieves look at the sisters; with gold (or in a doorway they have just reached) they look for the way out. */
    stoneFacing(cell, piece) {
        return STONE.angle(STONE.spoke(cell)) + (piece === 'King' ? 0 : Math.PI);
    },

    /** Puts the sisters, their light, the numbers and the hauls where <state> has them, at once. */
    placeSisters(state) {
        const T = this.board.temple, now = STONE.read(state);
        if (!T.dressed) { T.dressed = true; T.casters.forEach(m => this.shadows.addShadowCaster(m)); }
        T.sisters.rotation.y = now.awake ? STONE.angle(now.gaze) : 0.2;
        T.eyes.forEach(e => e.setEnabled(now.awake));
        T.beams.forEach((beam, k) => {
            beam.setEnabled(now.awake);
            if (now.awake) this.reachBeam(beam, this.beamEnd(state, now.gaze + k * 8));
        });
        const going = now.awake && state.result === 'InProgress';
        for (const { node, disc, k, half } of T.marks) {
            node.setEnabled(going);
            node.rotation.y = STONE.angle(now.gaze + now.dir * k + half * 8);
            disc.rotation.y = -node.rotation.y; // the number stays upright
        }
        T.homes.forEach((sacks, side) => sacks.forEach((s, k) => s.setEnabled(k < now.home[side])));
        T.waiting.forEach((crew, side) => {
            const stone = state.pieces.filter((p, i) => p === 'Statue' && state.counts[i] === side + 1).length;
            crew.forEach((thief, k) => thief.setEnabled(k < STONE.outside - stone));
        });
    },

    /** How far along a spoke she sees: to the first thief or statue, or the last space before the doorway. */
    beamEnd(state, spoke) {
        const s = ((spoke % 16) + 16) % 16;
        for (let r = 3; r >= 1; r--) if (state.pieces[r * 16 + s]) return STONE.radius[r] + 0.1;
        return 4.62;
    },

    reachBeam(beam, end) {
        const start = 0.95;
        beam.scaling.z = end - start;
        beam.position.z = beam.metadata.side * (start + end) / 2;
    },

    /** While a space the chosen thief can go to is pointed at: where the sisters would look then. */
    previewGaze(cell) {
        const T = this.board?.temple, state = this.state;
        if (!T) return;
        const now = STONE.read(state), from = state.selected;
        const on = now.awake && from != null && from < STONE.floor && cell >= 0 && cell < STONE.floor && state.validDestinations.includes(cell);
        for (const strip of T.preview) {
            strip.setEnabled(on);
            if (!on) continue;
            const a = STONE.angle(now.gaze + now.dir * STONE.steps(from, cell) + strip.metadata.half * 8), [x, z] = STONE.at(3.1, a);
            strip.position.x = x; strip.position.z = z; strip.rotation.y = a;
        }
    },

    /** The spaces a thief can go to carry the number of notches the sisters would turn. */
    markStoneMove(cell, from) {
        if (cell === STONE.sisters) { this.ring(cell, COLOURS.submit, 3, 0.07, true); return; }
        const steps = STONE.steps(from, cell);
        if (steps < 1 || steps > 3) return;
        const m = this.B.MeshBuilder.CreateGround('tts-to', { width: 0.56, height: 0.56 }, this.scene);
        m.position.copyFrom(this.markerPos(cell, 0.02));
        m.material = numeral(this.mats, steps); m.isPickable = false; m.parent = this.markerRoot;
        this.markers.push({ mesh: m, pulse: false });
    },

    /** The thief who moved last sleeps on it: he can't move this turn. */
    markStoneRest(state) {
        const cell = (state.counts?.[STONE.lastMoved[state.currentPlayer - 1]] ?? 0) - 1;
        if (cell < 0 || !state.clickable.length || state.clickable.includes(cell) || state.owners[cell] !== state.currentPlayer) return;
        const B = this.B;
        const z = B.MeshBuilder.CreatePlane('tts-zz', { size: 0.5 }, this.scene);
        z.billboardMode = B.Mesh.BILLBOARDMODE_ALL;
        z.position.copyFrom(this.cellPos(cell)); z.position.y += state.pieces[cell] === 'King' ? 1.45 : 1.05;
        z.material = this.mats.canvas('tts-zz', 128, 128, ctx => {
            ctx.fillStyle = '#ffffff'; ctx.strokeStyle = '#26313c'; ctx.lineWidth = 9; ctx.lineJoin = 'round';
            for (const [s, x, y] of [[84, 14, 112], [54, 74, 60]]) { ctx.font = `bold ${s}px Georgia, serif`; ctx.strokeText('z', x, y); ctx.fillText('z', x, y); }
        }, { alpha: true, gloss: 0, emissive: 0.8 });
        z.isPickable = false; z.parent = this.markerRoot;
        this.markers.push({ mesh: z, pulse: false });
    },

    wiggleSnakes() {
        if (!this.gfx?.animations || this.gfx.reduceMotion) return;
        const T = this.board?.temple, t = performance.now() / 1000;
        if (!T) return;
        const lively = STONE.read(this.state).awake ? 1 : 0.35;
        T.snakes.forEach((s, k) => {
            s.rotation.x = Math.sin(t * 1.7 * lively + k * 1.3) * 0.13;
            s.rotation.z = Math.sin(t * 1.3 * lively + k * 2.1) * 0.13;
        });
    },

    /** A move: the thief creeps, the sisters turn as far, and whoever they stop at turns to stone. */
    syncTurnToStone(state, next, before) {
        const B = this.B, T = this.board.temple, prev = this.pieces, pace = this.pace;
        const was = STONE.read(before), now = STONE.read(state);
        const changed = [...new Set([...prev.keys(), ...next.keys()])].filter(i => prev.get(i)?.key !== next.get(i)?.key);
        const [from, to] = state.lastMove ?? [];
        const mover = prev.get(from), landed = next.get(to);

        if (!was.awake && now.awake) {
            // They wake, and look round the temple before settling.
            for (const i of changed) { const e = this.spawn(i, next.get(i)); if (e) this.animateDrop(e, i, 200, false); }
            const start = T.sisters.rotation.y, end = STONE.angle(now.gaze) + TAU;
            this.placeSisters(state);
            T.marks.forEach(m => m.node.setEnabled(false));
            T.beams.forEach(b => this.reachBeam(b, 4.62));
            this.sfx('hiss');
            this.tweens.add({ owner: 'piece', duration: 1500, easing: ease.inOutCubic, update: t => { T.sisters.rotation.y = start + (end - start) * t; }, done: () => this.placeSisters(this.state) });
            return;
        }

        const steps = from < STONE.floor && to < STONE.floor ? STONE.steps(from, to) : 0;
        const refilled = next.get(from)?.piece === 'Pawn' && STONE.ring(from) === 0; // a waiting thief took the mover's doorway
        const forward = steps > 0 && was.awake && mover && landed && (!next.has(from) || refilled) && !prev.has(to)
            && ((was.gaze + was.dir * steps) % 16 + 16) % 16 === now.gaze;
        if (!forward) { // an undo, or a jump through a replay
            for (const i of changed) { prev.get(i)?.node.dispose(false, false); prev.delete(i); if (next.has(i)) this.spawn(i, next.get(i)); }
            this.placeSisters(state);
            return;
        }

        // The pieces as they will be, hidden until their moment.
        prev.delete(from);
        const token = mover.node;
        token.getChildMeshes().forEach(m => { m.isPickable = false; });
        const victims = changed.filter(i => i !== from && next.get(i)?.piece === 'Statue').map(i => {
            const old = i === to ? token : prev.get(i)?.node;
            prev.delete(i);
            const e = this.spawn(i, next.get(i));
            e?.node.setEnabled(false);
            return { cell: i, old, e };
        });
        const caughtLanding = landed.piece === 'Statue';
        const arrived = caughtLanding ? null : this.spawn(to, landed);
        arrived?.node.setEnabled(false);

        // Thieves who were waiting outside step into the doorways once their fellows are stone.
        const fresh = changed.filter(i => i !== to && next.has(i) && next.get(i).piece !== 'Statue').map(i => {
            prev.get(i)?.node.dispose(false, false); prev.delete(i);
            const e = this.spawn(i, next.get(i));
            e?.node.setEnabled(false);
            return { cell: i, e };
        });

        // Creep, a hop to a space: along the spoke, or round the ring.
        const hop = pace * 0.62, walk = hop * steps;
        const r0 = STONE.radius[STONE.ring(from)], r1 = STONE.radius[STONE.ring(to)], a0 = STONE.angle(STONE.spoke(from));
        let turn = STONE.angle(STONE.spoke(to)) - a0;
        turn = Math.atan2(Math.sin(turn), Math.cos(turn));
        const facing = turn ? a0 + Math.sign(turn) * Math.PI / 2 : a0 + (r1 < r0 ? Math.PI : 0);
        let foot = -1;
        this.tweens.add({
            owner: 'piece', duration: walk, update: t => {
                const f = t * steps, k = Math.min(steps - 1, Math.floor(f)), u = ease.inOutCubic(f - k), p = (k + u) / steps;
                const [x, z] = STONE.at(r0 + (r1 - r0) * p, a0 + turn * p);
                token.position.set(x, 0.01 + Math.sin(Math.PI * u) * 0.2, z);
                token.rotation.y = facing + turn * p;
                token.rotation.x = Math.sin(Math.PI * u) * 0.12;
                if (k !== foot) { if (foot >= 0) this.sfx('land'); foot = k; }
            },
            done: () => {
                token.rotation.x = 0;
                this.sfx('land');
                if (landed.piece === 'King' && mover.piece !== 'King') this.sfx('coin');
                if (caughtLanding) token.rotation.y = this.stoneFacing(to, mover.piece);
                else { token.dispose(false, false); arrived?.node.setEnabled(true); }
            },
        });

        // Gold brought home flies to the gang's stand.
        const side = now.home.findIndex((n, k) => n > was.home[k]);
        const spot = side >= 0 ? T.homes[side][Math.min(now.home[side], T.homes[side].length) - 1] : null; // a point may also be for a rival turned to stone
        let inTheAir = side >= 0 && STONE.ring(to) === 0;
        if (inTheAir) {
            const place = spot, bag = goldSack(B, this.scene, this.mats, 1.35);
            const [x, z] = STONE.xz(to), end = place?.position ?? new B.Vector3(x, 0, z);
            bag.getChildMeshes().forEach(m => { m.isPickable = false; });
            bag.setEnabled(false);
            this.tweens.add({
                owner: 'piece', delay: walk, duration: pace * 1.8, easing: ease.inOutCubic,
                update: t => { bag.setEnabled(true); bag.position.set(x + (end.x - x) * t, 0.8 + (end.y - 0.8) * t + Math.sin(Math.PI * t) * 1.6, z + (end.z - z) * t); bag.rotation.y = t * TAU; },
                done: () => { inTheAir = false; bag.dispose(false, false); place?.setEnabled(true); this.sfx('coin'); if (place) this.burst(end.add(new B.Vector3(0, 0.4, 0)), '#ffe58a', '#f2c230', 26, 1.8); },
            });
        }

        // The sisters turn, a scrape of stone for each notch.
        const start = STONE.angle(was.gaze), sweep = was.dir * steps * STONE.notch;
        let notch = 0, begun = false;
        this.tweens.add({
            owner: 'piece', delay: walk + 40, duration: pace * (0.35 + 0.5 * steps), easing: ease.inOutCubic,
            update: t => {
                if (!begun) { begun = true; T.marks.forEach(m => m.node.setEnabled(false)); T.beams.forEach(b => this.reachBeam(b, 4.62)); this.sfx('grind'); }
                T.sisters.rotation.y = start + sweep * t;
                const n = Math.floor(t * steps + 1e-6);
                if (n > notch && n < steps) this.sfx('grind');
                notch = n;
            },
            done: () => {
                this.placeSisters(state);
                if (inTheAir) spot?.setEnabled(false); // it lands on the stand by itself
                else if (spot) { this.sfx('coin'); this.burst(spot.position.add(new B.Vector3(0, 0.4, 0)), '#ffe58a', '#f2c230', 26, 1.8); }
                for (const { cell, e } of fresh) { if (e) { e.node.setEnabled(true); this.animateDrop(e, cell, 120, false); } }
                for (const v of victims) {
                    v.old?.dispose(false, false);
                    if (!v.e) continue;
                    v.e.node.setEnabled(true);
                    const p = this.cellPos(v.cell);
                    this.burst(p.add(new B.Vector3(0, 0.45, 0)), '#e8ffb0', '#8c9088', 36, 2);
                    this.dust(p); this.squash(v.e);
                }
                if (victims.length) this.sfx('petrify');
            },
        });
    },
};
