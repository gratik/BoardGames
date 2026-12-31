// Procedural studio HDR-like environment cube map (zero external files, instant startup).
// Gives PBR materials (wood clearcoat, brass/gold, glass, marble, slate, clam-shell) warm key
// softbox reflections, cool sky fill, crisp rim highlights and a subtle walnut tabletop bounce.

function smoothstep(edge0, edge1, x) {
    const t = Math.max(0, Math.min(1, (x - edge0) / (edge1 - edge0)));
    return t * t * (3 - 2 * t);
}

function dot3(ax, ay, az, bx, by, bz) {
    return ax * bx + ay * by + az * bz;
}

function norm3(x, y, z) {
    const l = Math.hypot(x, y, z) || 1;
    return [x / l, y / l, z / l];
}

// Key softbox (front-right-above, warm daylight), cool fill (left-above), crisp back-right rim strip,
// and an overhead ceiling bounce panel for natural specular shapes on curved pieces.
const KEY_DIR = norm3(0.52, 0.72, -0.46);
const FILL_DIR = norm3(-0.74, 0.56, -0.22);
const RIM_DIR = norm3(0.32, 0.42, 0.85);
const TOP_DIR = norm3(-0.08, 0.99, 0.08);

function sampleStudioLinear(dx, dy, dz) {
    // Base studio gradient: dark neutral-charcoal studio walls, warm tabletop bounce below horizon,
    // softly lit warm-cool dome above.
    const up = smoothstep(-0.15, 0.85, dy);
    const horizon = Math.exp(-Math.pow(dy * 3.8, 2));

    let r = 0.09 + 0.24 * up + 0.12 * horizon;
    let g = 0.08 + 0.26 * up + 0.11 * horizon;
    let b = 0.07 + 0.30 * up + 0.10 * horizon;

    // Warm dark-wood tabletop bounce under the horizon so brass/glass undersides never go dead black.
    const floor = smoothstep(0.05, -0.75, dy);
    r += floor * 0.14;
    g += floor * 0.085;
    b += floor * 0.045;

    // Warm rectangular-feeling key softbox (soft falloff lobe + crisp inner core).
    const keyDot = Math.max(0, dot3(dx, dy, dz, KEY_DIR[0], KEY_DIR[1], KEY_DIR[2]));
    const keySoft = smoothstep(0.55, 0.985, keyDot);
    const keyCore = smoothstep(0.88, 0.995, keyDot);
    r += (keySoft * 1.15 + keyCore * 1.85) * 1.04;
    g += (keySoft * 1.15 + keyCore * 1.85) * 0.97;
    b += (keySoft * 1.15 + keyCore * 1.85) * 0.86;

    // Cool soft fill panel.
    const fillDot = Math.max(0, dot3(dx, dy, dz, FILL_DIR[0], FILL_DIR[1], FILL_DIR[2]));
    const fill = smoothstep(0.45, 0.96, fillDot);
    r += fill * 0.55;
    g += fill * 0.68;
    b += fill * 0.88;

    // Crisp rim light strip behind the board (makes piece silhouettes sparkle).
    const rimDot = Math.max(0, dot3(dx, dy, dz, RIM_DIR[0], RIM_DIR[1], RIM_DIR[2]));
    const rim = smoothstep(0.72, 0.985, rimDot);
    r += rim * 1.55;
    g += rim * 1.38;
    b += rim * 1.12;

    // Broad overhead diffuser for satin wood sheen.
    const topDot = Math.max(0, dot3(dx, dy, dz, TOP_DIR[0], TOP_DIR[1], TOP_DIR[2]));
    const top = smoothstep(0.60, 0.97, topDot);
    r += top * 0.65;
    g += top * 0.67;
    b += top * 0.70;

    return [r, g, b];
}

// Convert face index (0:+X, 1:-X, 2:+Y, 3:-Y, 4:+Z, 5:-Z) and (u, v) in [-1, 1] to world direction.
function faceDir(face, u, v) {
    switch (face) {
        case 0: return norm3(1, -v, -u);
        case 1: return norm3(-1, -v, u);
        case 2: return norm3(u, 1, v);
        case 3: return norm3(u, -1, -v);
        case 4: return norm3(u, -v, 1);
        default: return norm3(-u, -v, -1);
    }
}

export const STUDIO_PRESETS = Object.freeze({
    warm: Object.freeze({ r: 1.05, g: 0.99, b: 0.91 }),
    daylight: Object.freeze({ r: 1.0, g: 1.0, b: 1.0 }),
    cool: Object.freeze({ r: 0.94, g: 0.99, b: 1.06 }),
});

export function isStudioPreset(name) {
    return typeof name === 'string' && Object.prototype.hasOwnProperty.call(STUDIO_PRESETS, name);
}

/**
 * Builds and returns a Babylon RawCubeTexture representing a bright studio environment
 * suitable for `scene.environmentTexture`. Uses float RGBA when supported, otherwise
 * tone-compressed RGBA8 (always works on software WebGL / mobile GPUs).
 */
export function createStudioEnvironment(B, scene, caps, size = 128, preset = 'warm') {
    const tint = isStudioPreset(preset) ? STUDIO_PRESETS[preset] : STUDIO_PRESETS.warm;
    const useFloat = !!(caps?.floatTex);
    const faces = [];
    for (let f = 0; f < 6; f++) {
        const data = useFloat ? new Float32Array(size * size * 4) : new Uint8Array(size * size * 4);
        let p = 0;
        for (let y = 0; y < size; y++) {
            const v = (2 * (y + 0.5)) / size - 1;
            for (let x = 0; x < size; x++) {
                const u = (2 * (x + 0.5)) / size - 1;
                const [dx, dy, dz] = faceDir(f, u, v);
                const [lr, lg, lb] = sampleStudioLinear(dx, dy, dz);
                const r = lr * tint.r;
                const g = lg * tint.g;
                const b = lb * tint.b;
                if (useFloat) {
                    data[p++] = r;
                    data[p++] = g;
                    data[p++] = b;
                    data[p++] = 1;
                } else {
                    // Mild Reinhard shoulder + gamma encoding for 8-bit storage so highlights stay smooth.
                    const tr = r / (1 + r * 0.35);
                    const tg = g / (1 + g * 0.35);
                    const tb = b / (1 + b * 0.35);
                    data[p++] = Math.min(255, Math.round(Math.pow(Math.max(0, tr), 1 / 2.2) * 255));
                    data[p++] = Math.min(255, Math.round(Math.pow(Math.max(0, tg), 1 / 2.2) * 255));
                    data[p++] = Math.min(255, Math.round(Math.pow(Math.max(0, tb), 1 / 2.2) * 255));
                    data[p++] = 255;
                }
            }
        }
        faces.push(data);
    }

    const type = useFloat ? B.Constants.TEXTURETYPE_FLOAT : B.Constants.TEXTURETYPE_UNSIGNED_BYTE;
    const cube = new B.RawCubeTexture(
        scene,
        faces,
        size,
        B.Constants.TEXTUREFORMAT_RGBA,
        type,
        true,
        false,
        B.Constants.TEXTURE_TRILINEAR_SAMPLINGMODE,
    );
    cube.name = 'studio-hdr-env';
    cube.gammaSpace = !useFloat;
    cube.coordinatesMode = B.Texture.CUBIC_MODE;

    // Smooth analytic spherical harmonics so matte PBR surfaces get rich warm-key / cool-fill
    // diffuse irradiance without any GPU readback stall.
    if (B.SphericalPolynomial) {
        const sp = new B.SphericalPolynomial();
        sp.x = new B.Vector3(0.42, 0.36, 0.28);
        sp.y = new B.Vector3(0.24, 0.25, 0.28);
        sp.z = new B.Vector3(-0.08, -0.06, -0.02);
        sp.xx = new B.Vector3(0.08, 0.07, 0.06);
        sp.yy = new B.Vector3(0.06, 0.06, 0.08);
        sp.zz = new B.Vector3(0.07, 0.06, 0.05);
        sp.xy = new B.Vector3(0.05, 0.04, 0.03);
        sp.yz = new B.Vector3(-0.02, -0.02, -0.01);
        sp.zx = new B.Vector3(-0.02, -0.02, -0.01);
        cube.sphericalPolynomial = sp;
    }

    return cube;
}
