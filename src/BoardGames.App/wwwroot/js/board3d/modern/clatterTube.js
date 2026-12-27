// The fall in Clatter's tube, step by step, so that it can be shown. It repeats MarbleTube.cs: change both together.
// Only for show: where the marbles end up is what the rules say.

const LINES = 5, LAYERS = 6, R = 0.5, REACH = R + 0.09, OUT = -1.2, STEP = 1 / 60, WINDOW = 40, LONGEST = 1800, PATIENCE = 900;
export const TUBE = { lines: LINES, glass: 2.62, stick: 0.09, reach: REACH, touch: 0.03, scale: 1000, zero: 5000 };

/** Whether a marble at [x, y, z] lies on or against a stick. */
export function touches([x, y, z], stick) {
    const layer = Math.floor(stick / LINES), side = (layer % 2 === 0 ? z : x) - (stick % LINES - 2);
    return Math.hypot(side, y - layer) < REACH + TUBE.touch;
}

/** Lets marbles (a Map of number to [x, y, z]) fall among the sticks left (a Set). Returns the frames: arrays of places, null once out. */
export function fall(marbles, sticks) {
    const ids = [...marbles.keys()].sort((a, b) => a - b), n = ids.length;
    const p = ids.map(i => [...marbles.get(i)]), v = ids.map(() => [0, 0, 0]), inside = ids.map(() => true), frames = [];
    let mark = p.map(a => [...a]), nudges = 0, last = 0;
    const has = Array.from({ length: LAYERS * LINES }, (_, s) => sticks.has(s));
    for (let step = 1; step <= LONGEST; step++) {
        if (advance(p, v, inside, n, has)) last = step;
        frames.push(p.map((a, m) => (inside[m] ? [...a] : null)));
        if (step % WINDOW) continue;
        let most = 0;
        for (let m = 0; m < n; m++) if (inside[m]) for (let k = 0; k < 3; k++) most = Math.max(most, Math.abs(p[m][k] - mark[m][k]));
        if (most < 0.09) {
            const still = nudges >= 4 || step > PATIENCE, balances = m => inside[m] && supports(p, inside, m, has) < 2;
            if (still && !p.some((_, m) => balances(m))) break;
            const by = p.map((_, m) => (!still ? 0.03 : balances(m) ? 0.25 : 0));
            for (let m = 0; m < n; m++) {
                const way = (ids[m] + nudges) % 4;
                p[m][0] += way < 2 ? by[m] : -by[m];
                p[m][2] += way === 0 || way === 3 ? by[m] : -by[m];
            }
            nudges++;
        } else { nudges = 0; last = step; }
        mark = p.map(a => [...a]);
    }
    return { ids, frames: frames.slice(0, Math.max(1, last)) };
}

/** How many things carry marble m: sticks, the glass and other marbles. */
function supports(p, inside, m, has) {
    const a = p[m];
    let k = Math.hypot(a[0], a[2]) > TUBE.glass - R - TUBE.touch ? 1 : 0;
    has.forEach((on, st) => { if (on && a[1] > Math.floor(st / LINES) - R && touches(a, st)) k++; });
    p.forEach((b, o) => { if (o !== m && inside[o] && Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]) < 1 + TUBE.touch && b[1] - a[1] < R) k++; });
    return k;
}

function advance(p, v, inside, n, has) {
    const was = p.map(a => [...a]);
    let left = false; // whether a marble came out at the bottom
    for (let m = 0; m < n; m++) {
        if (!inside[m]) continue;
        v[m][1] -= 14 * STEP;
        for (let k = 0; k < 3; k++) p[m][k] += v[m][k] * STEP;
    }
    for (let pass = 0; pass < 5; pass++) {
        for (let m = 0; m < n; m++) {
            if (!inside[m]) continue;
            const a = p[m];
            for (let o = m + 1; o < n; o++) {
                if (!inside[o]) continue;
                const b = p[o], x = b[0] - a[0], y = b[1] - a[1], z = b[2] - a[2], d2 = x * x + y * y + z * z;
                if (d2 >= 1 || d2 < 1e-9) continue;
                const d = Math.sqrt(d2), push = (1 - d) / d / 2;
                a[0] -= x * push; a[1] -= y * push; a[2] -= z * push;
                b[0] += x * push; b[1] += y * push; b[2] += z * push;
            }
            const low = Math.max(0, Math.ceil(a[1] - REACH)), high = Math.min(LAYERS - 1, Math.floor(a[1] + REACH));
            for (let layer = low; layer <= high; layer++) {
                const k = layer % 2 === 0 ? 2 : 0;
                for (let line = 0; line < LINES; line++) {
                    if (!has[layer * LINES + line]) continue;
                    const side = a[k] - (line - 2), up = a[1] - layer, d2 = side * side + up * up;
                    if (d2 >= REACH * REACH || d2 < 1e-9) continue;
                    const d = Math.sqrt(d2), push = (REACH - d) / d;
                    a[k] += side * push; a[1] += up * push;
                }
            }
            const from = a[0] * a[0] + a[2] * a[2], most = TUBE.glass - R;
            if (from > most * most) { const f = most / Math.sqrt(from); a[0] *= f; a[2] *= f; }
        }
    }
    for (let m = 0; m < n; m++) {
        if (!inside[m]) continue;
        for (let k = 0; k < 3; k++) v[m][k] = (p[m][k] - was[m][k]) / STEP * 0.985;
        if (p[m][1] < OUT) { inside[m] = false; left = true; }
    }
    return left;
}
