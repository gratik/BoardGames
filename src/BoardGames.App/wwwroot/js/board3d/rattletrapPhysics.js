// The physics of Rattletrap's wall: marbles falling under gravity, rolling, spinning and knocking into things
// that turn on a pin. Mirrors Core/Services/RattletrapPhysics.cs line for line: both use only + − × ÷ and
// square roots in the same order, so the board can replay exactly the run the rules worked out.
// A unit is the width of one cup; x runs from 0 (left) to 9, y up from the cups.

export const TRAP = {
    width: 9, cups: 9, places: 18, hatches: 9, top: 9.35, radius: 0.21, balls: 6,
    dt: 0.001, gravity: 55, maxSteps: 14000,
    ledges: [6.2, 3.2],
    EMPTY: 0, PLANK: 1, SEESAW: 2, SPRING: 3, WINDMILL: 4, MALLET: 5, SPARE: 6, BELL: 7,
    // The cells of RattletrapRules the board needs.
    size: 20, floor: 0, mice: 20, plates: 40, wall: 80, tools: 100, hatch: 105, info: 120, ranWall: 140, ranMice: 160,
    PICKED: 0, AIM: 1, WOUND: 2, RUNS: 4, DROP: 5, PHASE: 6, CAUGHT: 7, CUPS: 8, TURN: 9, BELLS: 11,
};
const T = TRAP;
const PLANK_C = 0.9205048534524404, PLANK_S = 0.39073112848927377; // 23 degrees
const TILT_C = 0.9135454576426009, TILT_S = 0.4067366430758002;    // 24 degrees
// A windmill comes to rest at one of six angles, 15 degrees apart (it looks the same every 90).
const MILL_C = [1, 0.9659258262890683, 0.8660254037844387, 0.7071067811865476, 0.5, 0.25881904510252074];
const MILL_S = [0, 0.25881904510252074, 0.5, 0.7071067811865476, 0.8660254037844386, 0.9659258262890683];
const LEAN_C = 0.9998476951563913, LEAN_S = 0.01745240643728351;   // a mallet leans 1 degree

/** Where a place on the wall is: rows of 4, 3, 4, 3 and 4 from the top. */
export function placeAt(p) {
    let row = 0, left = p;
    while (left >= (row % 2 === 0 ? 4 : 3)) { left -= row % 2 === 0 ? 4 : 3; row++; }
    return { x: (row % 2 === 0 ? 1.5 : 2.5) + left * 2, y: 7.7 - row * 1.5, row };
}

/** A new marble at rest. */
const marble = (x, y, asleep) => ({ x, y, vx: 0, vy: 0, w: 0, live: true, asleep, cup: -1, still: 0 });

/**
 * Sets up a run. wall[p] is a part's kind × 10 + how it is turned; the marble is let go at dropX.
 */
export function setUp(wall, dropX) {
    const bars = [], rounds = [], rotors = [], balls = [marble(dropX, T.top, false)];
    for (let k = 1; k < T.cups; k++) bars.push({ ax: k, ay: 0, bx: k, by: 0.55, r: 0.06, y0: -1, y1: 0.9 });
    const bar = (ax, ay, bx, by, r, y) => bars.push({ ax, ay, bx, by, r, y0: y - 1.1, y1: y + 1.1 });
    // Ledges on the side walls, or most marbles would run straight down the sides.
    for (const y of T.ledges) { bar(0, y + 0.3, 0.62, y - 0.1, 0.07, y); bar(9, y + 0.3, 8.38, y - 0.1, 0.07, y); }
    for (let p = 0; p < T.places; p++) {
        const { x, y } = placeAt(p), code = wall[p] ?? 0, kind = Math.floor(code / 10), way = code % 10;
        if (kind === T.EMPTY) continue; // an empty place: a hole for a peg, and nothing to hit
        if (kind === T.PLANK) {
            const s = way === 0 ? PLANK_S : -PLANK_S; // way 0 runs down to the left
            bar(x - 0.72 * PLANK_C, y - 0.72 * s, x + 0.72 * PLANK_C, y + 0.72 * s, 0.07, y);
        } else if (kind === T.SPRING) rounds.push({ x, y, r: 0.36, place: p, bounce: 0.6, kick: 11 });
        else if (kind === T.BELL) rounds.push({ x, y, r: 0.3, place: p, bounce: 0.3, kick: 0 });
        else if (kind === T.SPARE) {
            bar(x - 0.3, y + 0.05, x - 0.05, y - 0.05, 0.05, y); bar(x + 0.05, y - 0.05, x + 0.3, y + 0.05, 0.05, y);
            if (balls.length < T.balls) balls.push(marble(x, y + 0.26, true));
        } else if (kind === T.SEESAW)
            rotors.push({ x, y, kind, place: p, c: TILT_C, s: way === 0 ? TILT_S : -TILT_S, w: 0, inertia: 0.9, drag: 1.5, asleep: true, arms: [[-0.78, 0, 0.78, 0, 0.07]] });
        else if (kind === T.WINDMILL)
            rotors.push({ x, y, kind, place: p, c: MILL_C[way], s: MILL_S[way], w: 0, inertia: 0.7, drag: 0.8, asleep: true, arms: [[-0.62, 0, 0.62, 0, 0.06], [0, -0.62, 0, 0.62, 0.06]] });
        else if (kind === T.MALLET)
            rotors.push({ x, y, kind, place: p, c: LEAN_C, s: way === 0 ? LEAN_S : -LEAN_S, w: 0, inertia: 1.6, drag: 0.6, asleep: true, arms: [[0, 0, 0, 0.6, 0.05], [-0.2, 0.62, 0.2, 0.62, 0.14]] });
    }
    return { balls, bars, rounds, rotors, rung: [], events: [] };
}

/** A marble against a thing: bounces it off with friction. The thing's surface moves at (ux, uy); rotor, if any, is pushed back. */
function hit(b, nx, ny, depth, ux, uy, bounce, kick, rotor, px, py) {
    b.x = b.x + nx * depth; b.y = b.y + ny * depth;
    const rvx = b.vx - ux, rvy = b.vy - uy;
    const vn = rvx * nx + rvy * ny;
    if (vn >= 0) return 0;
    // Marbles weigh 1; a solid ball's spin has 2/5 of r² behind it.
    let push = 1, arm = 0;
    if (rotor) { arm = (px - rotor.x) * ny - (py - rotor.y) * nx; push = 1 + arm * arm / rotor.inertia; }
    let out = -vn * bounce;
    if (-vn < 1.2) out = 0;
    if (kick > 0 && out < kick) out = kick;
    const j = (out - vn) / push;
    b.vx = b.vx + j * nx; b.vy = b.vy + j * ny;
    if (rotor) { rotor.w = rotor.w - arm * j / rotor.inertia; rotor.asleep = false; }
    // Friction along the surface, up to a third of the push: it sets the marble spinning, and so rolling.
    const tx = -ny, ty = nx;
    const vt = rvx * tx + rvy * ty - b.w * T.radius;
    let give = 3.5, armT = 0;
    if (rotor) { armT = (px - rotor.x) * ty - (py - rotor.y) * tx; give = 3.5 + armT * armT / rotor.inertia; }
    let f = -vt / give;
    const most = 0.33 * j;
    if (f > most) f = most; else if (f < -most) f = -most;
    b.vx = b.vx + f * tx; b.vy = b.vy + f * ty;
    b.w = b.w - f * 2.5 / T.radius;
    if (rotor) rotor.w = rotor.w - armT * f / rotor.inertia;
    return -vn;
}

/** The marble against a bar with round ends; returns how hard it struck (0 for not touching). */
function hitBar(b, ax, ay, bx, by, r, bounce, rotor) {
    const dx = bx - ax, dy = by - ay;
    let t = ((b.x - ax) * dx + (b.y - ay) * dy) / (dx * dx + dy * dy);
    if (t < 0) t = 0; else if (t > 1) t = 1;
    const px = ax + dx * t, py = ay + dy * t, ox = b.x - px, oy = b.y - py, rr = T.radius + r, d2 = ox * ox + oy * oy;
    if (d2 >= rr * rr || d2 <= 0) return 0;
    const d = Math.sqrt(d2), nx = ox / d, ny = oy / d, qx = px + nx * r, qy = py + ny * r;
    b.asleep = false;
    if (rotor) return hit(b, nx, ny, rr - d, -rotor.w * (qy - rotor.y), rotor.w * (qx - rotor.x), bounce, 0, rotor, qx, qy);
    return hit(b, nx, ny, rr - d, 0, 0, bounce, 0, null, 0, 0);
}

/** One step; false once every marble is in a cup and nothing swings. */
export function step(run, n) {
    const dt = T.dt, { balls, bars, rounds, rotors, events } = run;
    let going = false;
    for (const q of rotors) {
        if (q.asleep) continue;
        let pull = 0;
        if (q.kind === T.SEESAW) pull = q.s > 0 ? 3 : -3;       // it always lies one way or the other
        else if (q.kind === T.MALLET) pull = q.s * T.gravity * 0.9; // the head is heavy
        q.w = q.w + (pull - q.w * q.drag) * dt;
        const a = q.w * dt, c = q.c - q.s * a, s = q.s + q.c * a, len = Math.sqrt(c * c + s * s);
        q.c = c / len; q.s = s / len;
        if (q.kind === T.SEESAW) {
            if (q.s > TILT_S) { q.s = TILT_S; q.c = TILT_C; q.w = -q.w * 0.25; }
            else if (q.s < -TILT_S) { q.s = -TILT_S; q.c = TILT_C; q.w = -q.w * 0.25; }
        }
    }
    for (let i = 0; i < balls.length; i++) {
        const b = balls[i];
        if (!b.live || b.asleep) continue;
        going = true;
        b.vy = b.vy - T.gravity * dt;
        b.x = b.x + b.vx * dt; b.y = b.y + b.vy * dt;
        if (b.x < T.radius) hit(b, 1, 0, T.radius - b.x, 0, 0, 0.4, 0, null, 0, 0);
        else if (b.x > T.width - T.radius) hit(b, -1, 0, b.x - (T.width - T.radius), 0, 0, 0.4, 0, null, 0, 0);
        for (const w of bars) {
            if (b.y < w.y0 || b.y > w.y1) continue;
            const hard = hitBar(b, w.ax, w.ay, w.bx, w.by, w.r, 0.18, null);
            if (hard > 2.5) events.push([n, 0, -1]);
        }
        for (const o of rounds) {
            const ox = b.x - o.x, oy = b.y - o.y, rr = T.radius + o.r, d2 = ox * ox + oy * oy;
            if (d2 >= rr * rr || d2 <= 0) continue;
            const d = Math.sqrt(d2), hard = hit(b, ox / d, oy / d, rr - d, 0, 0, o.bounce, o.kick, null, 0, 0);
            if (o.r === 0.3) { if (!run.rung.includes(o.place)) { run.rung.push(o.place); events.push([n, 2, o.place]); } }
            else if (hard > 2.5) events.push([n, o.kick > 0 ? 1 : 0, o.place]);
        }
        for (const q of rotors) {
            const fx = b.x - q.x, fy = b.y - q.y;
            if (fx * fx + fy * fy > 1.44) continue;
            for (const [ax, ay, bx, by, r] of q.arms) {
                const hard = hitBar(b, q.x + ax * q.c - ay * q.s, q.y + ax * q.s + ay * q.c, q.x + bx * q.c - by * q.s, q.y + bx * q.s + by * q.c, r, 0.15, q);
                if (hard > 2.5) events.push([n, 0, q.place]);
            }
        }
        for (let k = 0; k < balls.length; k++) {
            const o = balls[k];
            if (k === i || !o.live || k < i && !o.asleep) continue;
            const ox = b.x - o.x, oy = b.y - o.y, rr = T.radius * 2, d2 = ox * ox + oy * oy;
            if (d2 >= rr * rr || d2 <= 0) continue;
            const d = Math.sqrt(d2), nx = ox / d, ny = oy / d, half = (rr - d) / 2;
            b.x = b.x + nx * half; b.y = b.y + ny * half; o.x = o.x - nx * half; o.y = o.y - ny * half;
            o.asleep = false;
            const vn = (b.vx - o.vx) * nx + (b.vy - o.vy) * ny;
            if (vn >= 0) continue;
            const j = -vn * 0.9;
            b.vx = b.vx + j * nx; b.vy = b.vy + j * ny; o.vx = o.vx - j * nx; o.vy = o.vy - j * ny;
            if (-vn > 2.5) events.push([n, 0, -1]);
        }
        // One that has come to rest somewhere it shouldn't is shaken loose.
        if (b.vx * b.vx + b.vy * b.vy < 0.25) { b.still = b.still + 1; if (b.still > 350) { b.still = 0; b.vx = b.x < T.width / 2 ? 3 : -3; b.vy = 7; } } else b.still = 0;
        if (b.y < 0.1) {
            let cup = Math.floor(b.x);
            if (cup < 0) cup = 0; else if (cup > T.cups - 1) cup = T.cups - 1;
            b.live = false; b.cup = cup; events.push([n, 3, cup]);
        }
    }
    return going;
}

/** How a part is left after a run, as the digit that goes with its kind. */
export function restOf(q) {
    if (q.kind === T.SEESAW) return q.s > 0 ? 0 : 1;
    if (q.kind === T.MALLET) return q.s > 0 ? 1 : 0; // it is stood up again, leaning the other way to the side it fell
    let best = 0, most = -1;
    for (let k = 0; k < 6; k++) {
        // The cosine of the angle between, squared, for the nearer of the two pairs of arms.
        const c = q.c * MILL_C[k] + q.s * MILL_S[k], s = q.s * MILL_C[k] - q.c * MILL_S[k];
        const near = c * c > s * s ? c * c : s * s;
        if (near > most) { most = near; best = k; }
    }
    return best;
}

/** Runs to the end. Each marble's cup in the order they came down, the bells rung, and the wall as it is left. */
export function runAll(wall, dropX, each) {
    const run = setUp(wall, dropX);
    let n = 0;
    for (; n < T.maxSteps; n++) { if (!step(run, n)) break; each?.(run, n); }
    const after = [...wall];
    for (const q of run.rotors) if (!q.asleep) after[q.place] = q.kind * 10 + restOf(q);
    return { run, steps: n, cups: run.events.filter(e => e[1] === 3).map(e => e[2]), bells: run.rung.length, wall: after };
}
