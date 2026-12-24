// Cached materials and procedurally drawn textures (wood grain, felt, grids, labels).

function mulberry32(seed) {
    return function () {
        let t = (seed += 0x6d2b79f5);
        t = Math.imul(t ^ (t >>> 15), t | 1);
        t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
}

export function normaliseHex(hex, fallback = '#888888') {
    if (typeof hex !== 'string') return fallback;
    const h = hex.trim();
    if (/^#[0-9a-f]{6}$/i.test(h)) return h.toLowerCase();
    if (/^#[0-9a-f]{3}$/i.test(h)) return ('#' + [...h.slice(1)].map(c => c + c).join('')).toLowerCase();
    return fallback;
}

/** Mixes two #rrggbb colours; t = 0 → a, t = 1 → b. */
export function mixHex(a, b, t) {
    const pa = parseInt(normaliseHex(a).slice(1), 16), pb = parseInt(normaliseHex(b).slice(1), 16);
    const ch = (p, s) => (p >> s) & 255;
    const m = s => Math.round(ch(pa, s) + (ch(pb, s) - ch(pa, s)) * t);
    return '#' + ((1 << 24) | (m(16) << 16) | (m(8) << 8) | m(0)).toString(16).slice(1);
}

// Woods earned as rewards: each colour keeps its place from dark to light, so squares stay easy to tell apart.
const WOODS = {
    cherry: { h: 0.025, s: 0.55, l: v => v * 0.86 },
    ebony: { h: 0.07, s: 0.16, l: v => 0.04 + v * 0.5 },
    frost: { h: 0.57, s: 0.24, l: v => 0.32 + v * 0.64 },
    jade: { h: 0.43, s: 0.42, l: v => 0.06 + v * 0.74 },
};

/** A wood colour in an earned wood; unchanged when none is chosen. */
export function woodTone(hex, look) {
    const w = WOODS[look];
    if (!w) return hex;
    const n = parseInt(normaliseHex(hex).slice(1), 16), c = [n >> 16, (n >> 8) & 255, n & 255].map(v => v / 255);
    const l = Math.min(0.96, w.l((Math.max(...c) + Math.min(...c)) / 2));
    const q = l < 0.5 ? l * (1 + w.s) : l + w.s - l * w.s, p = 2 * l - q;
    const channel = t => {
        t = (t + 1) % 1;
        const v = t < 1 / 6 ? p + (q - p) * 6 * t : t < 1 / 2 ? q : t < 2 / 3 ? p + (q - p) * (2 / 3 - t) * 6 : p;
        return Math.round(v * 255).toString(16).padStart(2, '0');
    };
    return `#${channel(w.h + 1 / 3)}${channel(w.h)}${channel(w.h - 1 / 3)}`;
}

/**
 * The library as the piece factory sees it when a look for the pieces is chosen: plastic in a player's
 * colour comes out as glass, metal or marble; everything else (eyes, pips, dice) as it was.
 */
export function pieceMaterials(mats, look, playerColours) {
    if (!['glass', 'metal', 'marble'].includes(look)) return mats;
    const own = new Set(playerColours.filter(Boolean).map(c => normaliseHex(c)));
    const styled = Object.create(mats);
    styled.plastic = (hex, options = {}) => {
        const c = normaliseHex(hex);
        if (!own.has(c) || (options.alpha ?? 1) < 1) return mats.plastic(hex, options);
        return look === 'glass' ? mats.glass(c) : look === 'metal' ? mats.metal(c) : mats.marbled(c, 23);
    };
    return styled;
}

export function drawWoodGrain(ctx, size, base, grain, seed, lines = 90) {
    const rnd = mulberry32(seed);
    ctx.fillStyle = base;
    ctx.fillRect(0, 0, size, size);
    for (let i = 0; i < lines; i++) {
        const y0 = rnd() * size;
        const amp = 2 + rnd() * 7;
        const freq = ((1 + rnd() * 3) * Math.PI * 2) / size;
        const phase = rnd() * Math.PI * 2;
        ctx.strokeStyle = grain;
        ctx.globalAlpha = 0.04 + rnd() * 0.16;
        ctx.lineWidth = 0.6 + rnd() * 2.4;
        ctx.beginPath();
        for (let x = 0; x <= size; x += 8) {
            const y = y0 + Math.sin(x * freq + phase) * amp + Math.sin(x * freq * 3.1) * amp * 0.25;
            if (x === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
        }
        ctx.stroke();
    }
    ctx.globalAlpha = 1;
}

export function drawNoise(ctx, size, base, speck, seed, count = 4000, alpha = 0.08) {
    const rnd = mulberry32(seed);
    ctx.fillStyle = base;
    ctx.fillRect(0, 0, size, size);
    ctx.fillStyle = speck;
    for (let i = 0; i < count; i++) {
        ctx.globalAlpha = rnd() * alpha;
        ctx.fillRect(rnd() * size, rnd() * size, 1 + rnd() * 2, 1 + rnd() * 2);
    }
    ctx.globalAlpha = 1;
}

export class MaterialLibrary {
    constructor(B, scene) {
        this.B = B;
        this.scene = scene;
        this.cache = new Map();
    }

    color3(hex) {
        return this.B.Color3.FromHexString(normaliseHex(hex));
    }

    get(key, factory) {
        let m = this.cache.get(key);
        if (!m) {
            m = factory();
            this.cache.set(key, m);
        }
        return m;
    }

    /** Lacquered plastic / painted wood in a flat colour. */
    plastic(hex, { gloss = 0.5, emissive = 0, alpha = 1 } = {}) {
        const c = normaliseHex(hex);
        return this.get(`plastic:${c}:${gloss}:${emissive}:${alpha}`, () => {
            const m = new this.B.StandardMaterial(`plastic-${c}`, this.scene);
            m.diffuseColor = this.color3(c);
            m.specularColor = new this.B.Color3(gloss * 0.9, gloss * 0.9, gloss * 0.9);
            m.specularPower = 16 + gloss * 112;
            if (emissive) m.emissiveColor = this.color3(c).scale(emissive);
            if (alpha < 1) m.alpha = alpha;
            return m;
        });
    }

    /** Metal (gold crowns, etc). */
    metal(hex) {
        const c = normaliseHex(hex);
        return this.get(`metal:${c}`, () => {
            const m = new this.B.StandardMaterial(`metal-${c}`, this.scene);
            m.diffuseColor = this.color3(c).scale(0.75);
            m.specularColor = this.color3(c);
            m.specularPower = 180;
            m.emissiveColor = this.color3(c).scale(0.12);
            return m;
        });
    }

    /** Self-lit marker material for highlights; picked up by the glow layer. */
    glow(hex, alpha = 0.9) {
        const c = normaliseHex(hex);
        return this.get(`glow:${c}:${alpha}`, () => {
            const m = new this.B.StandardMaterial(`glow-${c}`, this.scene);
            m.diffuseColor = this.B.Color3.Black();
            m.specularColor = this.B.Color3.Black();
            m.emissiveColor = this.color3(c);
            m.alpha = alpha;
            m.disableLighting = true;
            return m;
        });
    }

    /** Material backed by a canvas you draw on once. */
    canvas(key, width, height, draw, { alpha = false, gloss = 0.2, emissive = 0 } = {}) {
        return this.get(`canvas:${key}`, () => {
            const tex = new this.B.DynamicTexture(`tex-${key}`, { width, height }, this.scene, true);
            const ctx = tex.getContext();
            if (alpha) ctx.clearRect(0, 0, width, height);
            draw(ctx, width, height);
            tex.update(true);
            tex.hasAlpha = alpha;
            tex.anisotropicFilteringLevel = 8;
            const m = new this.B.StandardMaterial(`mat-${key}`, this.scene);
            m.diffuseTexture = tex;
            m.specularColor = new this.B.Color3(gloss, gloss, gloss);
            m.specularPower = 32 + gloss * 96;
            if (alpha) m.useAlphaFromDiffuseTexture = true;
            if (emissive) m.emissiveColor = new this.B.Color3(emissive, emissive, emissive);
            return m;
        });
    }

    /** Polished, marbled resin in the given colour (backgammon checkers). */
    marbled(hex, seed) {
        const c = normaliseHex(hex);
        const light = mixHex(c, '#ffffff', 0.38), dark = mixHex(c, '#000000', 0.35);
        return this.canvas(`marble:${c}:${seed}`, 256, 256, (ctx, w) => {
            drawWoodGrain(ctx, w, c, light, seed, 40);
            ctx.globalCompositeOperation = 'multiply';
            drawWoodGrain(ctx, w, '#ffffff', dark, seed + 7, 30);
            ctx.globalCompositeOperation = 'source-over';
        }, { gloss: 0.85 });
    }

    /** Matte black slate with faint specks (Go stones). */
    slate() {
        return this.canvas('slate', 256, 256, (ctx, w) => drawNoise(ctx, w, '#1b1c1f', '#6b7280', 5, 5000, 0.18), { gloss: 0.28 });
    }

    /** Clam-shell white: cream with soft wavy growth bands (Go stones). */
    shell() {
        return this.canvas('shell', 256, 256, (ctx, w) => {
            ctx.fillStyle = '#f5f0e6';
            ctx.fillRect(0, 0, w, w);
            for (let y = 0; y < w; y += 3 + (y % 7)) {
                ctx.strokeStyle = '#d9cdb8';
                ctx.globalAlpha = 0.18 + ((y * 13) % 10) / 40;
                ctx.lineWidth = 1;
                ctx.beginPath();
                for (let x = 0; x <= w; x += 8) {
                    const yy = y + Math.sin(x / 19 + y) * 1.5;
                    if (x === 0) ctx.moveTo(x, yy); else ctx.lineTo(x, yy);
                }
                ctx.stroke();
            }
            ctx.globalAlpha = 1;
        }, { gloss: 0.7 });
    }

    /** Coloured glass: clear in the middle, denser and brighter at the edges. */
    glass(hex) {
        const c = normaliseHex(hex);
        return this.get(`glass:${c}`, () => {
            const B = this.B;
            const m = new B.StandardMaterial(`glass-${c}`, this.scene);
            const col = this.color3(c);
            m.diffuseColor = col.scale(0.75);
            m.specularColor = new B.Color3(1, 1, 1);
            m.specularPower = 220;
            m.emissiveColor = col.scale(0.22);
            m.opacityFresnelParameters = new B.FresnelParameters({ leftColor: B.Color3.White(), rightColor: new B.Color3(0.55, 0.55, 0.55), power: 2, bias: 0.1 });
            m.emissiveFresnelParameters = new B.FresnelParameters({ leftColor: col.scale(0.7).add(new B.Color3(0.15, 0.15, 0.15)), rightColor: col.scale(0.15), power: 3, bias: 0 });
            return m;
        });
    }

    wood(name, base, grain, seed, gloss = 0.25) {
        const look = this.boardLook ?? '';
        return this.canvas(`wood:${name}:${look}`, 512, 512, (ctx, w) => drawWoodGrain(ctx, w, woodTone(base, look), woodTone(grain, look), seed), { gloss });
    }

    image(url, gloss = 0.3) {
        return this.get(`image:${url}`, () => {
            const m = new this.B.StandardMaterial(`img-${url}`, this.scene);
            const tex = new this.B.Texture(url, this.scene, false, true);
            m.diffuseTexture = tex;
            m.specularColor = new this.B.Color3(gloss, gloss, gloss);
            return m;
        });
    }

    dispose() {
        for (const m of this.cache.values()) {
            m.diffuseTexture?.dispose();
            m.dispose();
        }
        this.cache.clear();
    }
}
