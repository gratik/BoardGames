// Rattletrap: a wall of planks, springs and windmills over a kitchen floor, mice below and a cage under every cup.
// The cells must match RattletrapRules; the marbles run by rattletrapPhysics.js, the same sums the rules did.
import { swapPieces, plate, roundRect, speckle, text } from './kit.js';
import { shapes, tag } from './toys.js';
import { ease } from '../tween.js';
import { TRAP, placeAt, setUp, step } from '../rattletrapPhysics.js';

const T = TRAP, HOLE = T.cups + 1, BASE = 2.0; // the cups' height above the floor
const X = x => x - T.width / 2, Y = y => y + BASE;
const CAGE_UP = 1.12, HOLE_X = 5.55;
const spaceX = at => at === 0 ? -HOLE_X : at === HOLE ? HOLE_X : at - 0.5 - T.width / 2;
const mouseAt = (at, seat) => [spaceX(at) + (seat % 2 ? 0.12 : -0.12), 0, -0.25 - seat * 0.42];
const LAMP = '#ffd54a', MARBLE = '#2f7fd6', SPARE = '#e2543a';

function build(B, scene, mats, s) {
    const root = new B.TransformNode('board', scene), cells = new Map(), kit = shapes({ B, scene, mats }, root), n = s.players ?? 2;
    const quiet = m => { m.isPickable = false; m.receiveShadows = true; return m; };
    const add = (i, pos, w, h, d, at = pos) => {
        const cell = { pos: new B.Vector3(...pos) };
        if (w) {
            const pick = B.MeshBuilder.CreateBox(`trap-pick-${i}`, { width: w, height: h, depth: d }, scene);
            pick.position.set(...at); pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
            cell.pick = pick;
        }
        cells.set(i, cell);
    };
    // The floor, chequered, a tile to each space.
    quiet(kit.box(13.6, 0.2, 3.6, mats.wood('trap-base', '#7a4f2c', '#4a2c14', 21, 0.3), [0, -0.12, -0.75]));
    quiet(kit.flat(12.6, 2.6, mats.canvas('trap-floor', 1260, 260, (ctx, w, h) => {
        speckle(ctx, w, h, '#efe6d2', 'rgba(120,90,50,0.07)', 'rgba(255,255,255,0.12)', 4000);
        for (let k = 0; k < 9; k++) {
            ctx.fillStyle = k % 2 ? '#d9b98a' : '#b9d3cf'; ctx.fillRect(180 + k * 100, 0, 100, h);
            text(ctx, `${k + 1}`, 230 + k * 100, h - 30, 34, 'rgba(60,40,20,0.6)', { font: 'system-ui, sans-serif' });
        }
        ctx.strokeStyle = 'rgba(80,55,30,0.35)'; ctx.lineWidth = 3;
        for (let k = 0; k <= 9; k++) { ctx.beginPath(); ctx.moveTo(180 + k * 100, 0); ctx.lineTo(180 + k * 100, h); ctx.stroke(); }
    }, { gloss: 0.25 }), [0, -0.01, -0.75]));
    // The skirting board behind, with a mouse hole at each end.
    quiet(kit.box(12.9, BASE - 0.1, 0.12, '#f3ead6', [0, (BASE - 0.1) / 2, 0.72]));
    for (const x of [-HOLE_X, HOLE_X]) {
        quiet(kit.box(1.45, 1.65, 0.5, '#e6d8b8', [x, 0.82, 0.45]));
        quiet(kit.flat(1.45, 1.65, mats.canvas('trap-hole', 145, 165, (ctx, w, h) => {
            ctx.fillStyle = '#e6d8b8'; ctx.fillRect(0, 0, w, h);
            ctx.fillStyle = '#1b130c'; ctx.beginPath(); ctx.arc(w / 2, 78, 48, Math.PI, 0); ctx.lineTo(w / 2 + 48, h); ctx.lineTo(w / 2 - 48, h); ctx.fill();
            ctx.strokeStyle = '#a5875a'; ctx.lineWidth = 5; ctx.beginPath(); ctx.arc(w / 2, 78, 50, Math.PI, 0); ctx.stroke();
        }), [x, 0.82, 0.19], [-Math.PI / 2, 0, 0]));
    }
    // The wall: a painted board in a frame, with a hole at every place a part can go.
    const top = T.top + 0.95, H = top;
    quiet(kit.box(T.width + 0.5, H + 0.2, 0.2, mats.wood('trap-wall', '#a8743f', '#7a4e26', 33, 0.2), [0, BASE + H / 2, 0.56]));
    quiet(kit.flat(T.width, H, mats.canvas('trap-panel', 1080, Math.round(H * 120), (ctx, w, h) => {
        speckle(ctx, w, h, '#2f5d62', 'rgba(0,0,0,0.08)', 'rgba(255,255,255,0.05)', 9000);
        ctx.strokeStyle = 'rgba(255,255,255,0.08)'; ctx.lineWidth = 2;
        for (let k = 1; k < 9; k++) { ctx.beginPath(); ctx.moveTo(k * 120, 0); ctx.lineTo(k * 120, h); ctx.stroke(); }
        for (let p = 0; p < T.places; p++) {
            const at = placeAt(p), x = at.x * 120, y = h - at.y * 120;
            ctx.fillStyle = 'rgba(255,255,255,0.13)'; ctx.beginPath(); ctx.arc(x, y, 26, 0, 7); ctx.fill();
            ctx.fillStyle = '#16292b'; ctx.beginPath(); ctx.arc(x, y, 9, 0, 7); ctx.fill();
        }
    }, { gloss: 0.1 }), [0, BASE + H / 2, 0.45], [-Math.PI / 2, 0, 0]));
    const frame = mats.wood('trap-frame', '#8a5a2e', '#5a3616', 8, 0.35);
    for (const x of [-1, 1]) quiet(kit.box(0.16, H + 0.2, 0.75, frame, [x * (T.width / 2 + 0.08), BASE + H / 2, 0.2]));
    quiet(kit.box(T.width + 0.5, 0.14, 0.75, frame, [0, BASE + H + 0.1, 0.2]));
    for (const y of T.ledges) for (const m of [-1, 1]) quiet(kit.box(0.76, 0.14, 0.5, frame, [m * (T.width / 2 - 0.31), Y(y + 0.1), 0.2], [0, 0, m * 0.573]));
    // Cups: posts between them, and a rail with their numbers.
    for (let k = 0; k <= T.cups; k++) quiet(kit.box(0.12, 0.62, 0.55, '#d8b15a', [X(k), Y(0.3), 0.18]));
    quiet(kit.box(T.width + 0.3, 0.1, 0.6, '#c99a3c', [0, Y(-0.03), 0.18]));
    // A cage under each cup, hanging from a cord.
    const wire = mats.metal('#c9ccd2'), cages = [];
    for (let k = 0; k < T.cups; k++) {
        const cage = new B.TransformNode(`trap-cage-${k}`, scene); cage.parent = root; cage.position.set(spaceX(k + 1), CAGE_UP, -0.75);
        const c = shapes({ B, scene, mats }, cage);
        for (const y of [0.02, 0.78]) { for (const z of [-0.92, 0.92]) quiet(c.box(0.92, 0.045, 0.045, wire, [0, y, z])); for (const x of [-0.45, 0.45]) quiet(c.box(0.045, 0.045, 1.86, wire, [x, y, 0])); }
        for (const z of [-0.92, 0.92]) for (const x of [-0.45, -0.15, 0.15, 0.45]) quiet(c.rod(0.018, 0.78, wire, [x, 0.4, z]));
        for (const x of [-0.45, 0.45]) for (const z of [-0.5, 0, 0.5]) quiet(c.rod(0.018, 0.78, wire, [x, 0.4, z]));
        quiet(c.box(0.92, 0.02, 1.86, mats.plastic('#c9ccd2', { alpha: 0.18 }), [0, 0.78, 0]));
        cages.push(cage);
    }
    // The hatches along the top.
    for (let h = 0; h < T.hatches; h++) {
        const x = X(h + 0.5), y = Y(T.top + 0.42);
        for (const m of [-1, 1]) quiet(kit.box(0.08, 0.42, 0.5, '#d8b15a', [x + m * 0.34, y, 0.18], [0, 0, m * -0.35]));
        add(T.hatch + h, [x, Y(T.top), 0.1], 0.98, 1.15, 0.9, [x, Y(T.top + 0.2), 0.1]);
    }
    // The shelf of spare parts on the right, the players' larders on the left.
    quiet(kit.box(2.2, 7.2, 0.14, mats.wood('trap-side', '#b98a55', '#8a6034', 14, 0.2), [6.35, BASE + 5.2, 0.5]));
    quiet(kit.flat(2.0, 0.62, mats.canvas('trap-parts-title', 400, 124, (ctx, w, h) => { ctx.fillStyle = '#fff4dc'; roundRect(ctx, 4, 4, w - 8, h - 8, 20); ctx.fill(); text(ctx, 'Spare parts', w / 2, h / 2 + 4, 58, '#4a2c14', { font: 'system-ui, sans-serif' }); }, { emissive: 0.2, alpha: true }), [6.35, BASE + 8.3, 0.4], [-Math.PI / 2, 0, 0]));
    for (let k = 0; k < 3; k++) add(T.tools + k, [6.35, BASE + 6.9 - k * 2.1, 0.1], 2.1, 2.0, 0.9);
    for (let p = 0; p < n; p++) add(T.plates + p, [-6.35, BASE + 7.6 - p * 1.5, 0.3]);
    add(T.info + T.WOUND, [-6.35, BASE + 7.6 - n * 1.5 - 0.3, 0.3]);
    add(T.info + T.AIM, [0, 0, 0]);
    for (let p = 0; p < T.places; p++) { const at = placeAt(p); add(T.wall + p, [X(at.x), Y(at.y), 0.1], 1.72, 1.36, 0.9); }
    for (let at = 0; at <= HOLE; at++) add(T.floor + at, [spaceX(at), 0, -1.55], at % HOLE ? 0.98 : 1.6, 1.0, 2.5, [spaceX(at), 0.45, -0.75]);
    for (let p = 0; p < n; p++) add(T.mice + p, mouseAt(0, p));
    return { root, cells, cages, vertical: false, camera: { alpha: -Math.PI / 2, beta: 1.42 }, markerLift: 0.02, hoverSize: 0.01 };
}

const angleOf = code => {
    const kind = Math.floor(code / 10), way = code % 10, side = way === 0 ? 1 : -1;
    return kind === T.PLANK ? side * 0.401426 : kind === T.SEESAW ? side * 0.418879 : kind === T.WINDMILL ? way * Math.PI / 12 : kind === T.MALLET ? side * 0.0174533 : 0;
};

/** A part, its pin at the origin. What turns hangs on root.metadata.turn; a spare marble is root.metadata.ball. */
function part(f, root, code, held) {
    const { B, scene, mats } = f, kind = Math.floor(code / 10), turn = new B.TransformNode('trap-turn', scene);
    turn.parent = root; turn.rotation.z = angleOf(code);
    const k = shapes(f, turn), still = shapes(f, root), face = [Math.PI / 2, 0, 0];
    const paint = hex => held ? mats.plastic(hex, { gloss: 0.4, emissive: 0.45 }) : mats.plastic(hex, { gloss: 0.4 });
    root.metadata = { turn };
    if (kind === T.PLANK) { k.box(1.58, 0.14, 0.5, held ? paint('#e0a860') : mats.wood('trap-plank', '#e0ac68', '#b57f3e', 5, 0.25), [0, 0, 0.08]); for (const x of [-0.5, 0.5]) k.rod(0.05, 0.03, '#6b4a28', [x, 0, -0.18], face); }
    else if (kind === T.SEESAW) { k.box(1.7, 0.14, 0.5, paint('#e8503a'), [0, 0, 0.08]); for (const x of [-0.7, 0.7]) k.box(0.26, 0.15, 0.52, paint('#fff1d0'), [x, 0, 0.08]); still.rod(0.13, 0.64, '#f2c53d', [0, 0, 0.05], face); }
    else if (kind === T.SPRING) { k.rod(0.36, 0.46, paint('#c23b8f'), [0, 0, 0.1], face); k.ring(0.58, 0.07, paint('#ffd9ef'), [0, 0, -0.13], face); for (let a = 0; a < 3; a++) k.box(0.44, 0.07, 0.03, paint('#ffe14d'), [0, 0, -0.145], [0, 0, a * Math.PI / 3]); }
    else if (kind === T.WINDMILL) { ['#f2b530', '#38a05a', '#e8503a', '#3a86d8'].forEach((c, n) => { const a = n * Math.PI / 2; k.box(0.62, 0.12, 0.48, paint(c), [Math.cos(a) * 0.34, Math.sin(a) * 0.34, 0.08], [0, 0, a]); }); k.rod(0.13, 0.6, '#fff8e6', [0, 0, 0.05], face); }
    else if (kind === T.MALLET) { k.box(0.1, 0.62, 0.12, '#c99c62', [0, 0.3, 0.08]); k.rod(0.14, 0.66, paint('#8a4fc0'), [0, 0.62, 0.08], [0, 0, Math.PI / 2]); for (const x of [-0.33, 0.33]) k.rod(0.145, 0.05, paint('#e9d6ff'), [x, 0.62, 0.08], [0, 0, Math.PI / 2]); still.rod(0.11, 0.6, '#f2c53d', [0, 0, 0.05], face); }
    else if (kind === T.SPARE) {
        for (const m of [-1, 1]) still.box(0.36, 0.1, 0.46, paint('#38a05a'), [m * 0.17, 0, 0.08], [0, 0, m * 0.38]);
        still.rod(0.05, 0.3, '#2b7a44', [0, -0.16, 0.08]);
        root.metadata.ball = still.ball(T.radius * 2, mats.marbled(SPARE, 5), [0, 0.26, 0.05]);
    } else if (kind === T.BELL) { const g = held ? paint('#ffd34d') : mats.metal('#ffc933'); k.ball(0.5, g, [0, 0.05, 0.05]); k.rod(0.34, 0.3, g, [0, -0.13, 0.05], [0, 0, 0], 0.22); k.ball(0.14, '#6b4a14', [0, -0.3, 0.05]); }
}

function cheese(k, n, at = [0, 0, 0], size = 1) {
    for (let j = 0; j < Math.min(3, n); j++) {
        const x = at[0] + [0, 0.2, -0.2][j] * size, z = at[2] + [0, 0.28, 0.24][j] * size, y = at[1] + 0.13 * size;
        k.rod(0.24 * size, 0.24 * size, '#ffcf3a', [x, y, z], [0, j * 1.3 + 0.5, 0]).scaling.z = 0.62;
        for (const [dx, dy] of [[-0.08, 0.04], [0.07, -0.03]]) k.ball(0.075 * size, '#d99a14', [x + dx * size, y + dy * size, z - 0.145 * size]);
    }
}

function mouse(f, root, owner, carries) {
    const hex = f.ownerHex(owner), body = new f.B.TransformNode('trap-mouse', f.scene), k = shapes(f, body);
    body.parent = root; body.scaling.setAll(1.15);
    k.ball(0.5, hex, [0, 0.24, 0.06], [1.05, 0.9, 1.25]);
    k.ball(0.32, hex, [0, 0.3, -0.3], [1, 0.95, 1.1]); k.ball(0.075, '#ffb3bd', [0, 0.28, -0.49]);
    for (const m of [-1, 1]) {
        k.rod(0.13, 0.04, hex, [m * 0.15, 0.48, -0.22], [Math.PI / 2, 0, 0]); k.rod(0.09, 0.045, '#ffc6cd', [m * 0.15, 0.48, -0.225], [Math.PI / 2, 0, 0]);
        k.ball(0.075, '#fff', [m * 0.075, 0.35, -0.44]); k.ball(0.045, '#15100c', [m * 0.075, 0.35, -0.475]);
    }
    k.tube([[0, 0.12, 0.3], [0.1, 0.08, 0.46], [0.28, 0.06, 0.5], [0.4, 0.12, 0.44]], 0.028, '#e79aa5');
    if (carries) { cheese(k, 1, [0, 0.42, 0.12], 0.9); tag(f, carries, 1.12, root, 0.46); }
    return body;
}

/** The chalk line: how the marble would start if let go dead on, up to its second knock, and never past the middle of the wall. */
function chalk(f, root, wall, h) {
    const run = setUp(wall, h + 0.5), k = shapes(f, root), white = f.mats.plastic('#ffffff', { emissive: 0.85 }), b = run.balls[0];
    let far = 0, x = b.x, y = b.y;
    for (let n = 0; n < 3000 && step(run, n) && b.y > 4.4 && run.events.length < 2; n++) {
        far += Math.sqrt((b.x - x) * (b.x - x) + (b.y - y) * (b.y - y)); x = b.x; y = b.y;
        if (far > 0.2) { far = 0; k.ball(0.075, white, [X(x), Y(y), -0.12]); }
    }
    k.ball(T.radius * 2, f.mats.marbled(MARBLE, 3), [X(h + 0.5), Y(T.top), 0.05]);
}

function piece(f, kind, owner, variant) {
    const [k, a, b, c] = variant.split('|'), root = f.root(`trap-${variant}`), kit = shapes(f, root);
    if (k === 'cheese') { cheese(kit, +a, [0, 0, 0.75], 1.05); if (+a > 1) tag(f, a, 0.62, root, 0.36); }
    else if (k === 'mouse') { mouse(f, root, owner, +a); root.metadata = { passClicks: true }; }
    else if (k === 'larder') {
        const p = plate(f, owner, a, `of ${b}`, { w: 1.9, d: 1.3 });
        p.parent = root; p.rotation.x = -Math.PI / 2; p.scaling.setAll(1);
    } else if (k === 'wind') {
        // A lamp for each turn of the key; all lit, and the wall is ready.
        const n = +b, lit = +a;
        kit.box(1.9, 1.05, 0.12, '#3a2a1a', [0, 0, 0.1]);
        for (let j = 0; j < n; j++) kit.ball(0.32, j < lit ? f.mats.plastic(LAMP, { emissive: 0.9 }) : '#5a4a3a', [(j - (n - 1) / 2) * 0.44, 0.2, 0]);
        kit.flat(1.8, 0.42, f.mats.canvas(`trap-wind-${lit >= n}`, 360, 84, (ctx, w, h) => { ctx.fillStyle = '#3a2a1a'; ctx.fillRect(0, 0, w, h); text(ctx, lit >= n ? 'Wound up!' : 'Winding…', w / 2, h / 2 + 3, 52, lit >= n ? '#ffe28a' : '#d8c4a4', { font: 'system-ui, sans-serif' }); }, { emissive: 0.3 }), [0, -0.26, 0.03], [-Math.PI / 2, 0, 0]);
    } else if (k === 'aim') chalk(f, root, b.split(',').map(Number), +a - 1);
    else part(f, root, +a, b === '1' || c === '1');
    return root;
}

/** One marble run from start to finish, as frames for the replay: marbles, turning parts and what is heard when. */
function film(s) {
    const wall = Array.from({ length: T.places }, (_, p) => s.counts[T.ranWall + p] ?? 0), run = setUp(wall, (s.counts[T.info + T.DROP] ?? 0) / 1000);
    const spin = run.balls.map(() => 0), snap = () => ({ balls: run.balls.map((b, i) => [b.x, b.y, spin[i], b.live]), rotors: run.rotors.map(q => Math.atan2(q.s, q.c)) });
    const frames = [snap()];
    for (let n = 0; n < T.maxSteps && step(run, n); n++) {
        run.balls.forEach((b, i) => { if (b.live) spin[i] += b.w * T.dt; });
        if (n % 16 === 15) frames.push(snap());
    }
    frames.push(snap());
    return { wall, frames, events: run.events, rotors: run.rotors.map(q => q.place), sleepers: run.balls.length };
}

const PACE = 1.35; // a little slower than life, to be followed by eye

function play(r, s, done) {
    const { frames, events, rotors, wall } = film(s), b = r.board, V = r.B.Vector3;
    const hold = new r.B.TransformNode('trap-run', r.scene); hold.parent = b.root;
    const k = shapes({ B: r.B, scene: r.scene, mats: r.mats }, hold);
    // The part that holds each spare marble gives it up to the run.
    const spares = []; wall.forEach((code, p) => { if (Math.floor(code / 10) === T.SPARE && spares.length < T.balls - 1) spares.push(p); });
    const balls = frames[0].balls.map((_, i) => { const m = k.ball(T.radius * 2, r.mats.marbled(i ? SPARE : MARBLE, i ? 5 : 3)); m.isPickable = false; r.shadows.addShadowCaster(m); return m; });
    for (const p of spares) r.pieces.get(T.wall + p)?.node.metadata?.ball?.setEnabled(false);
    r.pieces.get(T.info + T.AIM)?.node.setEnabled(false);
    const turns = rotors.map(p => r.pieces.get(T.wall + p)?.node.metadata?.turn);
    const pose = (at) => {
        const i = Math.min(frames.length - 1, Math.floor(at)), j = Math.min(frames.length - 1, i + 1), u = Math.min(1, at - i), p = frames[i], q = frames[j];
        balls.forEach((m, n) => {
            const [x0, y0, a0, live] = p.balls[n], [x1, y1, a1] = q.balls[n];
            m.position.set(X(x0 + (x1 - x0) * u), Y(live ? y0 + (y1 - y0) * u : 0.21), 0.05); m.rotation.z = a0 + (a1 - a0) * u;
        });
        turns.forEach((t, n) => {
            if (!t || t.isDisposed()) return;
            let d = q.rotors[n] - p.rotors[n];
            if (d > Math.PI) d -= 2 * Math.PI; else if (d < -Math.PI) d += 2 * Math.PI;
            t.rotation.z = p.rotors[n] + d * u;
        });
    };
    let heard = 0;
    const fallen = new Set(), length = (frames.length - 1) * 16;
    const cageFalls = cup => {
        if (fallen.has(cup)) return;
        fallen.add(cup);
        const cage = b.cages[cup];
        r.tweens.add({ owner: 'trap', duration: 230, easing: ease.inCubic, update: t => { cage.position.y = CAGE_UP * (1 - t); }, done: () => {
            r.sfx('capture');
            for (let p = 0; p < (s.players ?? 2); p++) if ((s.counts[T.ranMice + p] ?? 0) % 20 === cup + 1) shake(r, r.pieces.get(T.mice + p)?.node);
        } });
    };
    r.sfx('land');
    r.tweens.add({
        owner: 'trap', duration: length * PACE, easing: ease.linear,
        update: t => {
            pose(t * (frames.length - 1));
            while (heard < events.length && events[heard][0] <= t * length) {
                const [, what, where] = events[heard++];
                if (what === 3) cageFalls(where); else r.sfx(['seed', 'spring', 'bell'][what]);
                if (what === 2) ring(r, r.pieces.get(T.wall + where)?.node.metadata?.turn);
            }
        },
        done: () => {
            // Everyone has a moment to see who is under a cage; then the cages go up again.
            r.tweens.add({ owner: 'trap', delay: 900, duration: 420, easing: ease.inOutCubic, update: t => { for (const cup of fallen) b.cages[cup].position.y = CAGE_UP * t; }, done: () => { hold.dispose(false, false); done(); } });
        },
    });
    pose(0);
}

function shake(r, node) {
    if (!node) return;
    r.sfx('squeak');
    r.tweens.add({ owner: 'trap', duration: 850, easing: ease.linear, update: t => { if (!node.isDisposed()) node.rotation.y = Math.sin(t * 40) * 0.5 * (1 - t); } });
}

function ring(r, node) {
    if (node) r.tweens.add({ owner: 'trap', duration: 800, easing: ease.linear, update: t => { if (!node.isDisposed()) node.rotation.z = Math.sin(t * 30) * 0.45 * (1 - t); } });
}

/** Puts the board as the state says, and lets the mice scurry to where they now are. */
function settle(r, s, next) {
    const before = new Map();
    for (const [i, e] of r.pieces) if (i >= T.mice && i < T.plates) before.set(i, e.node.position.clone());
    const changed = swapPieces(r, next);
    let ate = false, fitted = false;
    for (const [i, was, now] of changed) {
        if (i < T.mice) ate = true;
        if (i >= T.wall && i < T.wall + T.places && now && was?.variant.split('|')[1] !== now.variant.split('|')[1]) fitted = true;
    }
    for (const [i, e] of r.pieces) if (i >= T.mice && i < T.plates) scurry(r, e, before.get(i), i - T.mice, (s.counts[i] ?? 0) % 20);
    if (fitted) r.sfx('land');
    if (ate) r.sfx('squeak');
}

function scurry(r, e, from, seat, at) {
    const end = new r.B.Vector3(...mouseAt(at, seat)), node = e.node;
    if (!from || !r.gfx.animations || r.B.Vector3.Distance(from, end) < 0.05) { node.position.copyFrom(end); return; }
    e.animating = true;
    const way = end.x > from.x ? -Math.PI / 2 : Math.PI / 2, far = Math.abs(end.x - from.x);
    r.tweens.add({
        owner: 'piece', duration: 220 + far * 90, easing: ease.inOutCubic,
        update: t => { r.B.Vector3.LerpToRef(from, end, t, node.position); node.position.y = Math.abs(Math.sin(t * far * 4)) * 0.09; node.rotation.y = t < 0.92 ? way : 0; },
        done: () => { node.position.copyFrom(end); node.rotation.y = 0; e.animating = false; },
    });
    node.position.copyFrom(from);
}

export default {
    build, piece,
    variant(s, i) {
        const n = s.counts[i] ?? 0, info = k => s.counts[T.info + k] ?? 0;
        if (i < T.mice) return `cheese|${n}`;
        if (i < T.plates) return `mouse|${Math.floor(n / 20)}|${n % 20}`;
        if (i < T.wall) return `larder|${n}|${s.variant === 1 ? 10 : 20}`;
        if (i < T.tools) return `part|${n}|${info(T.TURN) === i - T.wall + 1 ? 1 : 0}`;
        if (i < T.hatch) return `part|${n}|${info(T.PICKED) === i - T.tools + 1 ? 1 : 0}`;
        if (i === T.info + T.AIM) return `aim|${n}|${Array.from({ length: T.places }, (_, p) => s.counts[T.wall + p] ?? 0).join(',')}`;
        return `wind|${n}|${s.players ?? 2}`;
    },
    sync(r, s, next) {
        // While a marble is running the news waits; then it is caught up with, a step at a time.
        const b = r.board, now = r._trap?.board === b ? r._trap : (r._trap = { board: b, runs: null, waiting: [], busy: false });
        const runsOf = st => st.counts[T.info + T.RUNS] ?? 0;
        now.runs ??= r._trapRuns ?? runsOf(s);
        const take = st => {
            const fresh = runsOf(st) === now.runs + 1 && r.gfx.animations;
            now.runs = r._trapRuns = runsOf(st);
            const show = () => settle(r, st, r.desiredPieces(st));
            if (!fresh) { show(); return false; }
            now.busy = true;
            play(r, st, () => { if (r.board !== b || r.disposed) return; show(); now.busy = false; r.updateMarkers(r.state); catchUp(); });
            return true;
        };
        const catchUp = () => {
            if (now.busy || !now.waiting.length || r.board !== b) return;
            if (now.waiting.length > 12) now.waiting.splice(0, now.waiting.length - 1);
            if (take(now.waiting.shift())) return;
            r.updateMarkers(r.state);
            if (now.waiting.length) { now.busy = true; r.tweens.add({ owner: 'trap', duration: 380, update() { }, done: () => { now.busy = false; catchUp(); } }); }
        };
        now.waiting.push(s);
        catchUp();
        return true;
    },
    mark(r, i, s) {
        if (r._trap?.busy && r._trap.board === r.board) return; // nothing to click on until the marble is down
        const B = r.B, p = r.cellPos(i);
        const upright = (d, thick, z = -0.32, alpha = 0.85) => {
            const m = B.MeshBuilder.CreateTorus('trap-ring', { diameter: d, thickness: thick, tessellation: 40 }, r.scene);
            m.position.set(p.x, p.y, p.z + z); m.rotation.x = Math.PI / 2;
            r.addMarker(m, LAMP, alpha, true);
        };
        if (i <= HOLE) {
            const m = B.MeshBuilder.CreateGround('trap-space', { width: i % HOLE ? 0.86 : 1.2, height: 2.3 }, r.scene);
            m.position.set(p.x, 0.012, -0.75); r.addMarker(m, LAMP, 0.3, true); m.metadata = null; // no bloom
        } else if (i >= T.hatch && i < T.hatch + T.hatches) upright(0.62, 0.05);
        else if (i >= T.tools && i < T.hatch) upright(1.75, 0.045, -0.1, 0.55);
        else if (s.counts[T.info + T.PICKED]) upright(0.7, 0.05);
    },
};
