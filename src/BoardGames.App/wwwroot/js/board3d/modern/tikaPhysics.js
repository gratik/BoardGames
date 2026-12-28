// Keep in step with TikaPhysics.cs.
export function run(knots, aim, pitch, error, wind, stops, frame) {
    let slope = 0.38 + pitch * 0.28;
    let speed = (21 - 0.17 * (knots - 3) - 0.045 * error * error) / Math.sqrt(1 + slope * slope);
    let side = aim * 0.066 + error * 0.034;
    let v = speed / Math.sqrt(1 + side * side);
    let u = side * v;
    let h = slope, x = -side, z = -1;
    for (let i = 0; i < 5; i++) {
        x += side / 5;
        z += 0.2;
        h -= slope / 5;
        frame?.(x, z, h);
    }
    // One strike. A steep dash costs forward speed. A shallow one barely lifts.
    x = z = h = 0;
    let lift = speed * slope * 0.62;
    v *= 1 - 0.28 * slope;
    u *= 1 - 0.28 * slope;
    let flying = true;
    while (true) {
        x += u * 0.02;
        z += v * 0.02;
        if (flying) {
            h += lift * 0.02;
            lift -= 0.1962;
            u += wind * 0.024;
            v -= 0.012;
            if (h <= 0) {
                h = 0;
                flying = false;
                v *= 0.42;
                u *= 0.42;
            }
        }
        else {
            let length = Math.sqrt(u * u + v * v);
            if (length <= 0.12) break;
            u *= 1 - 0.12 / length;
            v *= 1 - 0.12 / length;
        }
        frame?.(x, z, h);
        if (x < -2 || x > 2 || z > 26) return [x, 0];
        if (!flying && stops != null && stops(x, z)) break;
    }
    return [x, z];
}
