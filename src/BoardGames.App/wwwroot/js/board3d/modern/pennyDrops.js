// The Penny Drops: a board standing between two players, with five notched wheels through it. The viewer's face is
// large, the other one small beside it, and a wheel turns on both. The wheels are dragged round: what falls is worked
// out here click by click, as PennyTable does it (the two must match), so a turn is seen while it is being made.
import { roundRect, speckle, text } from './kit.js';
import { shapes } from './toys.js';
import { ease } from '../tween.js';

const N = 16, HUB = 12, TURN = 10 * N, WAIT = 12 * N, HOME = 5, STAND = 14 * N, REST = STAND + 5, COUNT = STAND + 7, LAST = STAND + 8, OPEN = 15 * N;
const CLICKS = 6, STEP = Math.PI / 6, R = 1.15, RIDE = 0.83, COIN = 0.25;
const NOTCHES = [[0, 3, 7], [0, 5, 7], [0, 2, 5, 8], [0, 4], [0, 7]];
const DROPS = [[2, 8, 3, 2], [2, 4, 4, 10], [0, 6, 3, 0], [1, 6, 4, 0], [0, 4, 2, 10], [1, 8, 2, 2]];
const AT = [[-Math.sqrt(3) * R, R], [Math.sqrt(3) * R, R], [0, 0], [-Math.sqrt(3) * R, -R], [Math.sqrt(3) * R, -R]];
const HALF_W = 3.45, TOP = 3.3, FOOT = -3.35;
const BRASS = '#d9a83e', COPPER = '#b8693a', SILVER = '#d5dbe3', CREAM = '#f4e8cc', UP = 3.7, RED = '#a3262a', NAVY = '#1f3550';

const mod = n => ((n % 12) + 12) % 12;
/** A wheel's place as a side sees it, from its place as the first side does, or back again. */
const seen = (side, w) => side === 0 ? w : [1, 0, 2, 4, 3][w];
const wheelCell = (side, w) => (side * 5 + w) * N + HUB;

// ── How things stand, and what falls ────────────────────────────
// Pennies 1 to 5 are copper. With two colours each, 6 to 10 are the silver 1 to 5.

const silver = p => p > 5;
/** Whether a penny coming home now comes before its turn: each colour has its own order. */
const tooSoon = (f, p) => (silver(p) ? p - 5 : p) !== f.home.filter(q => silver(q) === silver(p)).length + 1;

export function read(s) {
    const n = i => s.counts[i] ?? 0, each = s.variant === 6 ? 10 : 5, all = Array.from({ length: each }, (_, k) => k + 1);
    const sides = [0, 1].map(side => {
        const wheels = [0, 1, 2, 3, 4].map(w => Array.from({ length: 12 }, (_, at) => { const i = (side * 5 + w) * N + at; return s.pieces[i] === 'Pawn' ? n(i) : 0; }));
        const wait = all.map((_, k) => n(WAIT + side * N + (k < HOME ? k : k + 1))).filter(p => p), out = new Set([...wait, ...wheels.flat()]);
        // Behind the curtain, all that is known is how many are home.
        const hidden = !s.pieces[wheelCell(side, 0)], home = hidden ? Array.from({ length: n(WAIT + side * N + HOME) }, (_, k) => k + 1) : all.filter(p => !out.has(p));
        return { hidden, wheels, wait, home };
    });
    return { each, order: [1, 3, 4, 5, 6].includes(s.variant), strict: s.variant === 5, stand: [0, 1, 2, 3, 4].map(w => n(STAND + w)), rest: n(REST) - 1, count: n(COUNT), sides };
}

const copy = t => ({ ...t, stand: [...t.stand], sides: t.sides.map(f => ({ ...f, wheels: f.wheels.map(w => [...w]), wait: [...f.wait], home: [...f.home] })) });
const isNotch = (t, side, w, at) => { const turned = t.stand[seen(side, w)]; return NOTCHES[w].includes(mod(side === 0 ? at - turned : at + turned)); };
const won = t => t.sides.some(f => f.home.length === t.each || f.lost);

/** One click of a wheel (named as the first side sees it), way 1 for clockwise as the first side sees it or -1. Changes t. */
function click(t, wheel, way) {
    t.stand[wheel] = mod(t.stand[wheel] + way);
    t.sides.forEach((f, side) => {
        if (f.hidden) return;
        const w = seen(side, wheel), d = side === 0 ? way : -way, was = f.wheels[w];
        f.wheels[w] = was.map((_, at) => was[mod(at - d)]);
        const free = (to, into) => isNotch(t, side, to, into) && !f.wheels[to][into];
        for (let more = true; more;) {
            more = false;
            for (const b of [3, 4]) {
                const p = f.wheels[b][6];
                if (!p) continue;
                f.wheels[b][6] = 0; more = true;
                const early = t.order && tooSoon(f, p);
                (early ? f.wait : f.home).push(p);
                if (early && t.strict) f.lost = true;
            }
            for (const [from, at, to, into] of DROPS) if (f.wheels[from][at] && free(to, into)) { f.wheels[to][into] = f.wheels[from][at]; f.wheels[from][at] = 0; more = true; }
            for (const top of w === 1 ? [1, 0] : [0, 1]) if (f.wait.length && free(top, 0)) { f.wheels[top][0] = f.wait.shift(); more = true; }
        }
    });
}

export function turned(t, wheel, clicks) {
    const next = copy(t);
    for (let k = 0; k < Math.abs(clicks) && !won(next); k++) click(next, wheel, Math.sign(clicks));
    return next;
}

// ── The board ───────────────────────────────────────────────────

const spotOf = at => [Math.sin(at * STEP), Math.cos(at * STEP)];
/** Along the rail or the cup: five lie in its flat middle, ten all the way down both ends of it. */
const along = (k, each, y) => {
    const x = each > 5 ? (k - 4.5) * 0.44 : (k - 2) * 0.54, past = Math.max(0, Math.abs(x) - 1.05) / (AT[1][0] - 1.05);
    return [x, y + (Math.sign(y) * 2.4 - y) * past];
};
const waitAt = (k, each) => along(k, each, 2.93), homeAt = (k, each) => along(k, each, -2.72);

function paintPanel(ctx, W, H, hex) {
    const u = W / (HALF_W * 2), px = (x, y) => [(x + HALF_W) * u, (TOP - y) * u];
    speckle(ctx, W, H, CREAM, 'rgba(120,80,30,0.05)', 'rgba(255,255,255,0.12)');
    // Fairground stripes round the edge.
    ctx.lineWidth = 0.16 * u; ctx.strokeStyle = RED; roundRect(ctx, 0.12 * u, 0.12 * u, W - 0.24 * u, H - 0.24 * u, 0.3 * u); ctx.stroke();
    ctx.lineWidth = 0.05 * u; ctx.strokeStyle = BRASS; roundRect(ctx, 0.27 * u, 0.27 * u, W - 0.54 * u, H - 0.54 * u, 0.22 * u); ctx.stroke();
    const trough = (pts, width, colour) => { ctx.strokeStyle = colour; ctx.lineWidth = width * u; ctx.lineCap = ctx.lineJoin = 'round'; ctx.beginPath(); pts.forEach((p, k) => ctx[k ? 'lineTo' : 'moveTo'](...px(...p))); ctx.stroke(); };
    for (const [width, colour] of [[0.7, BRASS], [0.6, NAVY]]) {
        // The rail at the top forks to both top wheels; the feet of the bottom wheels run into the cup.
        trough([[-AT[1][0], 2.4], [-1.05, 2.93], [1.05, 2.93], [AT[1][0], 2.4]], width, colour);
        trough([[-AT[1][0], -2.4], [-1.05, -2.72], [1.05, -2.72], [AT[1][0], -2.4]], width, colour);
    }
    for (const [x, y] of AT) { const [cx, cy] = px(x, y); ctx.fillStyle = 'rgba(31,53,80,0.9)'; ctx.beginPath(); ctx.arc(cx, cy, 1.17 * u, 0, 7); ctx.fill(); }
    // A star where the board is bare, in the side's colour.
    for (const x of [-2.2, 2.2]) {
        const [cx, cy] = px(x, 0);
        ctx.fillStyle = hex; ctx.beginPath();
        for (let k = 0; k < 10; k++) { const a = k * Math.PI / 5 - Math.PI / 2, q = (k % 2 ? 0.1 : 0.24) * u; ctx.lineTo(cx + Math.cos(a) * q, cy + Math.sin(a) * q); }
        ctx.closePath(); ctx.fill();
    }
}

function paintWheel(ctx, S, notches) {
    const c = S / 2, u = S / (2 * R), g = ctx.createRadialGradient(c * 0.7, c * 0.6, 0, c, c, c);
    ctx.clearRect(0, 0, S, S);
    g.addColorStop(0, '#f7d98a'); g.addColorStop(0.55, BRASS); g.addColorStop(1, '#a97620');
    ctx.fillStyle = g; ctx.beginPath(); ctx.arc(c, c, c - 1, 0, 7); ctx.fill();
    ctx.strokeStyle = 'rgba(80,48,8,0.55)'; ctx.lineWidth = 0.025 * u;
    for (const q of [1.12, 0.55]) { ctx.beginPath(); ctx.arc(c, c, q * u, 0, 7); ctx.stroke(); }
    // A tick for every click, so that turning shows.
    for (let k = 0; k < 12; k++) { const [x, y] = spotOf(k); ctx.beginPath(); ctx.moveTo(c + x * 0.4 * u, c - y * 0.4 * u); ctx.lineTo(c + x * 0.53 * u, c - y * 0.53 * u); ctx.stroke(); }
    ctx.save(); ctx.beginPath(); ctx.arc(c, c, c - 1, 0, 7); ctx.clip();
    for (const n of notches) {
        const [x, y] = spotOf(n);
        for (const [width, colour] of [[0.62, '#7a4f12'], [0.56, '#1a1c22']]) {
            ctx.strokeStyle = colour; ctx.lineWidth = width * u; ctx.lineCap = 'round';
            ctx.beginPath(); ctx.moveTo(c + x * RIDE * u, c - y * RIDE * u); ctx.lineTo(c + x * 1.3 * u, c - y * 1.3 * u); ctx.stroke();
        }
    }
    ctx.restore();
}

function build(B, scene, mats, s) {
    const root = new B.TransformNode('board', scene), cells = new Map(), hexes = [s.xColor, s.oColor];
    const still = m => { m.isPickable = false; return m; };
    const plane = (name, w, h, mat, parent, x, y, z) => { const m = still(B.MeshBuilder.CreatePlane(name, { width: w, height: h }, scene)); m.material = mat; m.parent = parent; m.position.set(x, y, z); return m; };
    const faces = [0, 1].map(side => {
        const face = new B.TransformNode(`penny-face-${side}`, scene), kit = shapes({ B, scene, mats }, face), H = TOP - FOOT;
        face.parent = root;
        still(kit.box(HALF_W * 2 + 0.24, H + 0.24, 0.3, mats.wood('penny-frame', '#7a4a28', '#42240f', 19, 0.4), [0, (TOP + FOOT) / 2, 0.16]));
        plane('penny-panel', HALF_W * 2, H, mats.canvas(`penny-panel-${hexes[side]}`, 1024, Math.round(1024 * H / (HALF_W * 2)), (ctx, w, h) => paintPanel(ctx, w ?? 1024, h ?? Math.round(1024 * H / (HALF_W * 2)), hexes[side]), { gloss: 0.25 }), face, 0, (TOP + FOOT) / 2, 0.004);
        for (const x of [-HALF_W + 0.5, HALF_W - 0.5]) still(kit.box(0.5, 0.35, 2, '#4a2a14', [x, FOOT - 0.28, 0.16]));
        for (const x of [-HALF_W, HALF_W]) still(kit.ball(0.42, mats.metal(BRASS), [x, TOP + 0.3, 0.16]));
        // The cup's lip.
        still(kit.box(2.9, 0.07, 0.26, mats.metal(BRASS), [0, -3.02, -0.1]));
        const wheels = AT.map(([x, y], w) => {
            const node = new B.TransformNode(`penny-wheel-${side}-${w}`, scene);
            node.parent = face; node.position.set(x, y, -0.12);
            plane('penny-wheel', R * 2, R * 2, mats.canvas(`penny-wheel-${w}`, 512, 512, ctx => paintWheel(ctx, 512, NOTCHES[w]), { alpha: true, gloss: 0.7 }), node, 0, 0, 0);
            const knob = still(B.MeshBuilder.CreateCylinder('penny-knob', { diameterBottom: 0.62, diameterTop: 0.5, height: 0.2, tessellation: 36 }, scene));
            knob.rotation.x = -Math.PI / 2; knob.position.z = -0.1; knob.material = mats.metal(RED); knob.parent = node;
            still(shapes({ B, scene, mats }, node).box(0.09, 0.4, 0.06, CREAM, [0, 0.02, -0.21]));
            const rests = plane('penny-rests', R * 2, R * 2, mats.canvas('penny-rests', 256, 256, ctx => {
                ctx.clearRect(0, 0, 256, 256); ctx.fillStyle = 'rgba(20,24,34,0.5)'; ctx.beginPath(); ctx.arc(128, 128, 127, 0, 7); ctx.fill();
                ctx.fillStyle = 'rgba(20,24,34,0.85)'; roundRect(ctx, 66, 104, 124, 48, 22); ctx.fill(); text(ctx, 'rests', 128, 129, 36, '#fff');
            }, { alpha: true, gloss: 0, emissive: 0.5 }), face, x, y, -0.4);
            rests.setEnabled(false);
            const pick = B.MeshBuilder.CreateDisc(`penny-pick-${side}-${w}`, { radius: R, tessellation: 32, sideOrientation: B.Mesh.DOUBLESIDE }, scene);
            pick.isVisible = false; pick.parent = face; pick.position.set(x, y, -0.3); pick.metadata = { cell: wheelCell(side, w) };
            cells.set(wheelCell(side, w), { pos: new B.Vector3(), pick });
            return { node, rests, pick };
        });
        const pennies = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10].map(k => {
            const metal = silver(k) ? SILVER : COPPER, ink = silver(k) ? hexes[side] : '#fff', field = silver(k) ? '#f3f6f9' : hexes[side];
            const p = new B.TransformNode(`penny-${side}-${k}`, scene);
            p.parent = face;
            const rim = still(B.MeshBuilder.CreateCylinder('penny-rim', { diameter: COIN * 2, height: 0.09, tessellation: 36 }, scene));
            rim.rotation.x = Math.PI / 2; rim.material = mats.metal(metal); rim.parent = p;
            plane('penny-front', COIN * 2, COIN * 2, mats.canvas(`penny-${hexes[side]}-${k}`, 128, 128, ctx => {
                ctx.clearRect(0, 0, 128, 128);
                ctx.fillStyle = metal; ctx.beginPath(); ctx.arc(64, 64, 63, 0, 7); ctx.fill();
                ctx.fillStyle = field; ctx.beginPath(); ctx.arc(64, 64, 52, 0, 7); ctx.fill();
                text(ctx, `${silver(k) ? k - 5 : k}`, 65, 69, 78, ink, { weight: 800 });
            }, { alpha: true, gloss: 0.5, emissive: 0.25 }), p, 0, 0, -0.05);
            return { node: p, off: [0, 0], t: 1 };
        });
        // The curtain over a side that mustn't be seen.
        const curtain = plane('penny-curtain', 6.5, 4.85, mats.canvas('penny-curtain', 768, 573, ctx => {
            for (let x = 0; x < 768; x++) { const v = Math.sin(x / 14) * 0.5 + 0.5; ctx.fillStyle = `rgb(${90 + v * 80},${14 + v * 18},${20 + v * 18})`; ctx.fillRect(x, 0, 1, 573); }
            ctx.fillStyle = BRASS; ctx.fillRect(0, 0, 768, 16); ctx.fillRect(0, 557, 768, 16); text(ctx, 'The other side', 384, 286, 76, CREAM);
        }, { gloss: 0.1 }), face, 0, 0.35, -0.45);
        curtain.setEnabled(false);
        return { root: face, wheels, pennies, curtain };
    });
    for (let k = 0; k < 2 * CLICKS; k++) cells.set(TURN + Math.floor(k / CLICKS) * N + k % CLICKS, { pos: new B.Vector3() });

    // Round the wheel in hand: a rim that says whether it may be let go, and how far it has turned.
    const rim = still(B.MeshBuilder.CreateTorus('penny-guide', { diameter: 2 * R + 0.05, thickness: 0.09, tessellation: 64 }, scene));
    rim.rotation.x = Math.PI / 2; rim.unframed = true; rim.parent = root; rim.setEnabled(false);
    const tag = plane('penny-tag', 1.1, 0.55, null, root, 0, 0, 0);
    tag.unframed = true; tag.renderingGroupId = 1; tag.setEnabled(false);

    const pd = { faces, rim, tag, mats, small: s.compact ? 0.42 : 0.55, front: -1, lean: 0, base: null, view: null, wheel: 0, a: 0, n: 0, mode: 'still', pending: null };
    lay(pd, 0); pd.lean = 0;
    const tick = scene.onBeforeRenderObservable.add(() => step(pd, Math.min(60, scene.getEngine().getDeltaTime())));
    root.onDisposeObservable.add(() => scene.onBeforeRenderObservable.remove(tick));
    return { root, cells, vertical: false, upright: true, hoverSize: 0.001, camera: { alpha: -Math.PI / 2, beta: 1.42 }, markerLift: 0.02, pd };
}

// ── Showing it ──────────────────────────────────────────────────

/** Where a face stands: 0 in front, 1 the small one beside it. */
const slot = (pd, back) => ({ scale: 1 - (1 - pd.small) * back, x: (HALF_W * (1 + pd.small) + 0.4) * back });

/** Sets the faces out: the first side's in front when lean is 0, the second's when it is 1. */
function lay(pd, lean) {
    pd.faces.forEach((f, side) => {
        const back = side === 0 ? lean : 1 - lean, { x, scale } = slot(pd, back);
        f.root.scaling.setAll(scale);
        f.root.position.set(x, UP * scale, (side === 0 ? -1.6 : 1.6) * Math.sin(Math.PI * back));
    });
}

function placeOf(pd, side, penny) {
    const f = pd.view.sides[side];
    let k = f.wait.indexOf(penny);
    if (k >= 0) return { key: `wait${k}`, xy: waitAt(k, pd.view.each) };
    for (let w = 0; w < 5; w++) {
        const at = f.wheels[w].indexOf(penny);
        if (at < 0) continue;
        const moving = seen(side, w) === pd.wheel ? (pd.a - pd.n) * (side === 0 ? 1 : -1) : 0, [x, y] = spotOf(at + moving);
        return { key: `wheel${w}`, xy: [AT[w][0] + x * RIDE, AT[w][1] + y * RIDE], at };
    }
    k = f.home.indexOf(penny);
    return k >= 0 ? { key: 'home', xy: homeAt(k, pd.view.each) } : null;
}

/** Takes a new view of how things stand. A penny that is somewhere else falls there from where it was. */
function show(pd, view, wheelTurns = false) {
    let fell = 0, home = 0;
    const was = pd.view, places = was && pd.faces.map((f, side) => f.pennies.map((p, k) => placeOf(pd, side, k + 1)));
    return done => { // called once the angle has been changed to match
        pd.view = view;
        pd.faces.forEach((f, side) => f.pennies.forEach((p, k) => {
            const now = placeOf(pd, side, k + 1), then = places?.[side][k];
            if (!now || !then || now.key === then.key && (wheelTurns || now.at === then.at)) return;
            p.off = [then.xy[0] + p.off[0] * (1 - p.t * p.t) - now.xy[0], then.xy[1] + p.off[1] * (1 - p.t * p.t) - now.xy[1]];
            p.t = pd.r?.gfx?.animations === false ? 1 : 0;
            fell++;
            if (now.key === 'home') home++;
        }));
        done?.(fell, home);
    };
}

/** Turns the wheel in hand to an angle, in clicks from where it stood, letting fall what falls on the way. */
function turnTo(pd, a) {
    const n = Math.round(a), way = Math.sign(n - pd.n);
    while (pd.n !== n) {
        const finish = show(pd, turned(pd.base, pd.wheel, pd.n + way), true);
        pd.n += way; pd.a = pd.n;
        finish((fell, home) => { pd.r?.sfx('land'); if (fell) pd.r?.sfx('capture'); if (home) pd.r?.sfx('chime', 120); });
    }
    pd.a = a;
}

/** Everything stands as the game says: nothing in hand. */
function settle(pd, state) {
    const next = read(state);
    // Pennies already in the cup keep their places in it.
    if (pd.view) next.sides.forEach((f, side) => { const old = pd.view.sides[side].home; if (!f.hidden && old.length === f.home.length && old.every(p => f.home.includes(p))) f.home = [...old]; });
    const finish = show(pd, next);
    pd.base = next; pd.a = pd.n = 0; pd.mode = 'still';
    finish();
    pd.faces.forEach((f, side) => {
        const hidden = next.sides[side].hidden;
        f.curtain.setEnabled(hidden);
        f.wheels.forEach((w, k) => w.rests.setEnabled(!hidden && seen(side, k) === next.rest && state.result === 'InProgress'));
    });
    guide(pd);
}

/** The face in front: the viewer's, or with two at one screen, that of whoever is to move. */
const frontOf = (pd, s) => (s.clickable.length ? s.currentPlayer : pd.front >= 0 ? pd.front + 1 : s.viewer ?? 1) % 2 === 0 ? 1 : 0; // partners sit on the same side

function face(r, s, now) {
    const pd = r.board.pd, front = frontOf(pd, s);
    if (front !== pd.front) { pd.front = front; if (now) { pd.lean = front; lay(pd, front); } }
    pd.faces.forEach((f, side) => f.wheels.forEach(w => { w.pick.isPickable = side === front; }));
    aim(r, s);
}

/** Puts the wheels' cells where the wheels are, and the "how far" cells round the wheel picked. */
function aim(r, s) {
    const pd = r.board.pd, V = r.B.Vector3, at = (side, x, y) => { const { scale: k, x: left } = slot(pd, side === pd.front ? 0 : 1); return new V(left + x * k, (UP + y) * k, -0.45); };
    for (let side = 0; side < 2; side++) AT.forEach(([x, y], w) => { r.board.cells.get(wheelCell(side, w)).pos = at(side, x, y); });
    const picked = [s.selected, s.hint, s.spotlight?.[0]].find(i => i != null && i < TURN && i % N === HUB) ?? wheelCell(pd.front, 2), w = Math.floor(picked / N) % 5;
    for (let k = 0; k < 2 * CLICKS; k++) {
        const n = k % CLICKS + 1, way = k < CLICKS ? 1 : -1, [x, y] = spotOf(way * (n === CLICKS ? n - 0.36 : n));
        r.board.cells.get(TURN + (way > 0 ? 0 : N) + n - 1).pos = at(pd.front, AT[w][0] + x * 1.06, AT[w][1] + y * 1.06).add(new V(0, 0, -0.1));
    }
}

function guide(pd) {
    const on = pd.mode === 'held', w = seen(pd.front, pd.wheel);
    pd.rim.setEnabled(on); pd.tag.setEnabled(on && pd.n !== 0);
    if (!on) return;
    const mine = pd.front === 0 ? pd.n : -pd.n, may = mine !== 0 && (pd.open >> (mine > 0 ? mine - 1 : CLICKS - mine - 1) & 1);
    pd.rim.position.set(AT[w][0], UP + AT[w][1], -0.32);
    pd.rim.material = pd.mats.glow(mine === 0 ? '#ffffff' : may ? '#22c55e' : '#f59e0b', 0.95);
    if (!mine) return;
    pd.tag.position.set(AT[w][0], UP + AT[w][1], -0.62);
    pd.tag.material = pd.mats.canvas(`penny-tag-${mine}-${may ? 1 : 0}`, 256, 128, ctx => {
        ctx.clearRect(0, 0, 256, 128); ctx.fillStyle = may ? '#15803d' : '#92580a'; roundRect(ctx, 4, 12, 248, 104, 50); ctx.fill();
        if (may) text(ctx, `${mine > 0 ? '↻' : '↺'} ${Math.abs(mine)}`, 128, 68, 72, '#fff', { font: 'system-ui, sans-serif' });
        else text(ctx, 'nothing falls', 128, 66, 36, '#fff', { font: 'system-ui, sans-serif' });
    }, { alpha: true, gloss: 0, emissive: 0.8 });
}

function step(pd, dt) {
    if (!pd.view) return;
    if (pd.mode === 'played') { // the other player's turn, click by click
        turnTo(pd, Math.sign(pd.goal) * Math.min(Math.abs(pd.goal), Math.abs(pd.a) + dt / 140));
        if (pd.a === pd.goal && (pd.wait -= dt) <= 0) land(pd);
    } else if (pd.mode === 'sent') { // let go: click into place, and wait for the game to say so
        turnTo(pd, pd.a + (pd.goal - pd.a) * Math.min(1, dt / 60));
        if (Math.abs(pd.a - pd.goal) < 0.01) pd.a = pd.goal;
        if (pd.pending) { if ((pd.wait -= dt) <= 0) land(pd); } else if ((pd.patience -= dt) <= 0) pd.mode = 'back';
    } else if (pd.mode === 'back') { // it can't stand there: back it goes
        const left = Math.abs(pd.a) - dt / 45;
        turnTo(pd, left <= 0 ? 0 : Math.sign(pd.a) * left);
        if (pd.a === 0) pd.mode = 'still';
    } else if (pd.mode === 'still' && pd.pending) land(pd);

    if (pd.lean !== pd.front && pd.front >= 0) {
        pd.turning = Math.min(1, (pd.turning ?? 0) + dt / 600);
        const t = ease.inOutCubic(pd.turning);
        lay(pd, pd.front === 1 ? t : 1 - t);
        if (pd.turning === 1) { pd.lean = pd.front; pd.turning = 0; }
    }
    pd.faces.forEach((f, side) => {
        const sign = side === 0 ? 1 : -1, hidden = pd.view.sides[side].hidden;
        f.wheels.forEach((w, k) => { const i = seen(side, k); w.node.rotation.z = -sign * STEP * (pd.base.stand[i] + (i === pd.wheel ? pd.a : 0)); });
        f.pennies.forEach((p, k) => {
            const at = placeOf(pd, side, k + 1);
            p.node.setEnabled(!!at);
            if (!at) return;
            p.t = Math.min(1, p.t + dt / 260);
            const left = 1 - p.t * p.t; // gathering speed as it falls
            p.node.position.set(at.xy[0] + p.off[0] * left, at.xy[1] + p.off[1] * left, hidden ? -0.5 : -0.2 - k * 0.004 - (p.t < 1 ? 0.1 : 0));
        });
    });
}

/** Takes up the position that was waiting for a turn to be shown. */
function land(pd) {
    const s = pd.pending;
    pd.pending = null;
    settle(pd, s);
    face(pd.r, s, false);
}

function start(r, s) {
    const pd = r.board.pd;
    pd.r = r; pd.pending = null; pd.view = null; pd.wheel = 0;
    settle(pd, s); face(r, s, true); step(pd, 0);
}

export default {
    build,
    piece: () => null, // everything is drawn here, from the counts
    variant: () => '',
    place: start,
    sync(r, s) {
        const pd = r.board.pd, count = s.counts[COUNT] ?? 0, stood = pd.pending ? pd.pending.counts : null;
        if (!pd.base) { start(r, s); return true; }
        if (stood && count === (stood[COUNT] ?? 0)) { pd.pending = s; return true; } // the same position, still being shown
        if (pd.pending) land(pd);
        const last = (s.counts[LAST] ?? 0) - 1, wheel = Math.floor(last / (2 * CLICKS)), clicks = (last % CLICKS + 1) * (last % (2 * CLICKS) < CLICKS ? 1 : -1);
        if (count === pd.base.count + 1 && r.gfx.animations) {
            pd.pending = s; pd.goal = clicks; pd.wait = 420;
            if (pd.mode === 'sent' && pd.wheel === wheel && pd.goal === clicks) return true;
            // Not what is in hand (or nothing is): show the turn from where the wheel stood.
            const finish = show(pd, copy(pd.base)); pd.a = pd.n = 0; finish();
            pd.wheel = wheel; pd.mode = 'played'; guide(pd);
        } else if (count !== pd.base.count || pd.mode === 'still' && JSON.stringify(read(s)) !== JSON.stringify({ ...pd.base })) { settle(pd, s); face(r, s, false); }
        else face(r, s, false);
        return true;
    },
    /** Takes hold of a wheel. Returns what follows the pointer, or null when there is no wheel to turn there. */
    grab(r) {
        const pd = r.board.pd, cell = r.pickCell();
        if (cell < 0 || cell >= TURN) return null;
        const w = Math.floor(cell / N) % 5, mine = [...r.clickable].some(i => i < TURN && i % N === HUB);
        if (pd.pending && mine) land(pd); // in a hurry: no need to watch the last turn to its end
        // Any wheel but the resting one can be tried on your turn, and goes back if nothing falls. The others are held
        // still, so that the board doesn't swing round instead.
        if (pd.mode !== 'still' || !mine || seen(pd.front, w) === pd.base.rest) return { move() { }, end() { } };
        const centre = r.cellPos(cell);
        const angle = () => {
            const ray = r.scene.createPickingRay(r.scene.pointerX, r.scene.pointerY, r.B.Matrix.Identity(), r.camera), t = (-0.2 - ray.origin.z) / ray.direction.z;
            const x = ray.origin.x + ray.direction.x * t - centre.x, y = ray.origin.y + ray.direction.y * t - centre.y;
            return Math.hypot(x, y) < 0.2 ? null : Math.atan2(x, y) / STEP; // clockwise from the top, in clicks
        };
        r.markerRoot.setEnabled(false);
        let last = angle(), total = 0;
        const sign = pd.front === 0 ? 1 : -1;
        pd.wheel = seen(pd.front, w); pd.open = r.state.counts[OPEN + w] ?? 0; pd.mode = 'held'; pd.a = pd.n = 0;
        guide(pd);
        return {
            move() {
                const now = angle();
                if (now === null) { last = null; return; }
                if (last !== null) {
                    let d = now - last;
                    d -= 12 * Math.round(d / 12); // the short way round
                    total = Math.max(-CLICKS, Math.min(CLICKS, total + d));
                }
                last = now;
                turnTo(pd, total * sign);
                guide(pd);
            },
            end() {
                r.markerRoot.setEnabled(true);
                const n = Math.round(total), k = n > 0 ? n - 1 : CLICKS - n - 1;
                if (n !== 0 && (pd.open >> k & 1)) {
                    pd.mode = 'sent'; pd.goal = n * sign; pd.patience = 4000;
                    r.invoke('OnSceneCellDrag', cell, TURN + (n > 0 ? 0 : N) + Math.abs(n) - 1);
                } else pd.mode = 'back';
                guide(pd);
            },
        };
    },
    /** A thin ring round each wheel that would drop something. */
    invite(r, i, s) {
        if (i >= TURN || i % N !== HUB || s.selected != null) return;
        const m = r.B.MeshBuilder.CreateTorus('penny-invite', { diameter: 2 * R - 0.06, thickness: 0.045, tessellation: 64 }, r.scene);
        m.rotation.x = Math.PI / 2; m.position.copyFrom(r.cellPos(i)); m.position.z = -0.24;
        r.addMarker(m, r.colours.valid, 0.85, false);
    },
    /** A numbered button on the rim of the wheel picked: click it to bring the wheel's top there. */
    mark(r, i, s) {
        if (i < TURN || s.selected == null) return; // not for a wheel the pointer is only passing over
        const way = i < TURN + N ? 1 : -1, n = i % N + 1, B = r.B;
        const m = B.MeshBuilder.CreatePlane('penny-turn', { size: 0.42 }, r.scene);
        m.position.copyFrom(r.cellPos(i));
        r.addMarker(m, r.colours.valid, 1, false);
        m.material = r.mats.canvas(`penny-turn-${way * n}`, 96, 96, ctx => {
            ctx.clearRect(0, 0, 96, 96); ctx.fillStyle = '#15803d'; ctx.beginPath(); ctx.arc(48, 48, 46, 0, 7); ctx.fill();
            ctx.strokeStyle = '#fff'; ctx.lineWidth = 5; ctx.beginPath(); ctx.arc(48, 48, 42, 0, 7); ctx.stroke(); text(ctx, `${n}`, 48, 52, 56, '#fff', { font: 'system-ui, sans-serif' });
        }, { alpha: true, gloss: 0, emissive: 0.7 });
        m.isPickable = true; m.metadata = { cell: i }; m.renderingGroupId = 1;
    },
};
