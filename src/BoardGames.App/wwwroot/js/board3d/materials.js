// Cached materials and procedurally drawn textures (wood grain, felt, marble, slate, shell, grids, labels).
// Supports both crisp StandardMaterial (balanced/fast fallback) and full PBRMaterial with procedural
// normal maps, roughness maps, clearcoat, sheen and metallic response (Photorealistic 3D mode).

function mulberry32(seed) {
    return function () {
        let t = (seed += 0x6d2b79f5);
        t = Math.imul(t ^ (t >>> 15), t | 1);
        t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
}

function clamp(v, lo, hi) {
    return v < lo ? lo : v > hi ? hi : v;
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
    // Subtle broad tonal variation across the plank (early/late wood growth).
    for (let i = 0; i < 6; i++) {
        const y = rnd() * size;
        const h = size * (0.06 + rnd() * 0.14);
        const g = ctx.createLinearGradient(0, y, 0, y + h);
        g.addColorStop(0, 'rgba(0,0,0,0)');
        g.addColorStop(0.5, i % 2 ? 'rgba(255,244,224,0.06)' : 'rgba(28,14,4,0.07)');
        g.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = g;
        ctx.fillRect(0, y, size, h);
    }
    for (let i = 0; i < lines; i++) {
        const y0 = rnd() * size;
        const amp = 2 + rnd() * 7;
        const freq = ((1 + rnd() * 3) * Math.PI * 2) / size;
        const phase = rnd() * Math.PI * 2;
        ctx.strokeStyle = grain;
        ctx.globalAlpha = 0.04 + rnd() * 0.17;
        ctx.lineWidth = 0.6 + rnd() * 2.4;
        ctx.beginPath();
        for (let x = 0; x <= size; x += 8) {
            const y = y0 + Math.sin(x * freq + phase) * amp + Math.sin(x * freq * 3.1) * amp * 0.25;
            if (x === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
        }
        ctx.stroke();
    }
    // Fine open-pore streaks that catch raking light in PBR normal maps.
    ctx.strokeStyle = grain;
    for (let i = 0; i < lines * 1.4; i++) {
        const x = rnd() * size;
        const y = rnd() * size;
        const len = 8 + rnd() * 34;
        ctx.globalAlpha = 0.05 + rnd() * 0.11;
        ctx.lineWidth = 0.7;
        ctx.beginPath();
        ctx.moveTo(x, y);
        ctx.lineTo(x + len, y + (rnd() - 0.5) * 1.2);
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

// Converts a grayscale luminance canvas into a tangent-space normal map + optional roughness map.
export function buildMapsFromCanvas(B, scene, key, sourceCtx, size, { strength = 1.6, minRough = 0.28, maxRough = 0.62, invertRough = false, maxAniso = 8 } = {}) {
    const src = sourceCtx.getImageData(0, 0, size, size).data;
    const h = new Float32Array(size * size);
    for (let i = 0, p = 0; i < h.length; i++, p += 4) {
        h[i] = (0.299 * src[p] + 0.587 * src[p + 1] + 0.114 * src[p + 2]) / 255;
    }

    const normalTex = new B.DynamicTexture(`nrm-${key}`, { width: size, height: size }, scene, true);
    const nCtx = normalTex.getContext();
    const nImg = nCtx.createImageData(size, size);
    const nd = nImg.data;

    const roughTex = new B.DynamicTexture(`rgh-${key}`, { width: size, height: size }, scene, true);
    const rCtx = roughTex.getContext();
    const rImg = rCtx.createImageData(size, size);
    const rd = rImg.data;

    const at = (x, y) => h[((y + size) % size) * size + ((x + size) % size)];
    for (let y = 0; y < size; y++) {
        for (let x = 0; x < size; x++) {
            const dx = (at(x + 1, y) - at(x - 1, y)) * strength;
            const dy = (at(x, y + 1) - at(x, y - 1)) * strength;
            const inv = 1 / Math.hypot(dx, dy, 1);
            const idx = (y * size + x) * 4;
            nd[idx] = Math.round((-dx * inv * 0.5 + 0.5) * 255);
            nd[idx + 1] = Math.round((-dy * inv * 0.5 + 0.5) * 255);
            nd[idx + 2] = Math.round((inv * 0.5 + 0.5) * 255);
            nd[idx + 3] = 255;

            const t = invertRough ? 1 - h[y * size + x] : h[y * size + x];
            const rv = Math.round(clamp(minRough + (maxRough - minRough) * t, 0.04, 1) * 255);
            rd[idx] = 0;       // metallic = 0
            rd[idx + 1] = rv;  // roughness in green channel
            rd[idx + 2] = 0;
            rd[idx + 3] = 255;
        }
    }
    nCtx.putImageData(nImg, 0, 0);
    normalTex.update(true);
    normalTex.gammaSpace = false;
    normalTex.anisotropicFilteringLevel = maxAniso;

    rCtx.putImageData(rImg, 0, 0);
    roughTex.update(true);
    roughTex.gammaSpace = false;
    roughTex.anisotropicFilteringLevel = maxAniso;

    return { normalTex, roughTex };
}

function makeMicroNormal(B, scene, size = 128, seed = 91) {
    const rnd = mulberry32(seed);
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = size;
    const ctx = canvas.getContext('2d');
    const img = ctx.createImageData(size, size);
    const d = img.data;
    const h = new Float32Array(size * size);
    for (let i = 0; i < h.length; i++) h[i] = rnd();
    const at = (x, y) => h[((y + size) % size) * size + ((x + size) % size)];
    for (let y = 0; y < size; y++) {
        for (let x = 0; x < size; x++) {
            // 1-pass box smooth so grain feels tactile instead of noisy aliasing.
            const sx = (at(x + 1, y) - at(x - 1, y)) * 0.65;
            const sy = (at(x, y + 1) - at(x, y - 1)) * 0.65;
            const inv = 1 / Math.hypot(sx, sy, 1);
            const idx = (y * size + x) * 4;
            d[idx] = Math.round((-sx * inv * 0.5 + 0.5) * 255);
            d[idx + 1] = Math.round((-sy * inv * 0.5 + 0.5) * 255);
            d[idx + 2] = Math.round((inv * 0.5 + 0.5) * 255);
            d[idx + 3] = 255;
        }
    }
    ctx.putImageData(img, 0, 0);
    const tex = new B.DynamicTexture('micro-normal', { width: size, height: size }, scene, true);
    tex.getContext().drawImage(canvas, 0, 0);
    tex.update(true);
    tex.gammaSpace = false;
    tex.uScale = tex.vScale = 2;
    return tex;
}

export class MaterialLibrary {
    constructor(B, scene, { pbr = false, maxAnisotropy = 8 } = {}) {
        this.B = B;
        this.scene = scene;
        this.pbr = pbr;
        this.maxAnisotropy = Math.min(maxAnisotropy, 16);
        this.cache = new Map();
        this.extraTextures = [];
        this.microNormal = null;
    }

    setPbr(enabled, maxAnisotropy) {
        if (maxAnisotropy) this.maxAnisotropy = Math.min(maxAnisotropy, 16);
        if (this.pbr === !!enabled) return false;
        this.dispose();
        this.pbr = !!enabled;
        return true;
    }

    getMicroNormal() {
        if (!this.microNormal) {
            this.microNormal = makeMicroNormal(this.B, this.scene);
        }
        return this.microNormal;
    }

    track(tex) {
        if (tex) this.extraTextures.push(tex);
        return tex;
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

    /** Lacquered plastic / painted wood / velvet felt in a flat colour. */
    plastic(hex, { gloss = 0.5, emissive = 0, alpha = 1 } = {}) {
        const c = normaliseHex(hex);
        return this.get(`plastic:${this.pbr}:${c}:${gloss}:${emissive}:${alpha}`, () => {
            if (this.pbr) {
                const m = new this.B.PBRMaterial(`pbr-plastic-${c}`, this.scene);
                const col = this.color3(c);
                m.albedoColor = col;
                m.metallic = 0.0;
                const isFelt = gloss <= 0.14;
                m.roughness = isFelt ? 0.90 : clamp(0.68 - gloss * 0.54, 0.14, 0.72);
                m.environmentIntensity = isFelt ? 0.55 : 0.95;
                if (typeof m.metallicF0Factor === 'number') m.metallicF0Factor = isFelt ? 0.18 : 0.95;
                if (isFelt && m.sheen) {
                    // Velvety wool/baize sheen on felt table inlays and trays.
                    m.sheen.isEnabled = true;
                    m.sheen.intensity = 0.45;
                    m.sheen.roughness = 0.85;
                    m.sheen.color = col.scale(1.25);
                } else if (gloss >= 0.35 && m.clearCoat) {
                    m.clearCoat.isEnabled = true;
                    m.clearCoat.intensity = clamp((gloss - 0.25) * 0.85, 0.15, 0.85);
                    m.clearCoat.roughness = clamp(0.28 - gloss * 0.22, 0.05, 0.28);
                }
                if (!emissive) {
                    m.bumpTexture = this.getMicroNormal();
                    m.bumpTexture.level = isFelt ? 0.18 : 0.045;
                }
                if (emissive) m.emissiveColor = col.scale(emissive);
                if (alpha < 1) {
                    m.alpha = alpha;
                    m.transparencyMode = this.B.PBRMaterial.PBRMATERIAL_ALPHABLEND;
                }
                return m;
            }
            const m = new this.B.StandardMaterial(`plastic-${c}`, this.scene);
            m.diffuseColor = this.color3(c);
            m.specularColor = new this.B.Color3(gloss * 0.9, gloss * 0.9, gloss * 0.9);
            m.specularPower = 16 + gloss * 112;
            if (emissive) m.emissiveColor = this.color3(c).scale(emissive);
            if (alpha < 1) m.alpha = alpha;
            return m;
        });
    }

    /** Real metallic brass/gold/silver/copper (high specular + studio reflections in PBR). */
    metal(hex) {
        const c = normaliseHex(hex);
        return this.get(`metal:${this.pbr}:${c}`, () => {
            if (this.pbr) {
                const m = new this.B.PBRMaterial(`pbr-metal-${c}`, this.scene);
                m.albedoColor = this.color3(c);
                m.metallic = 1.0;
                m.roughness = 0.20;
                m.environmentIntensity = 1.25;
                if (typeof m.metallicF0Factor === 'number') m.metallicF0Factor = 1.0;
                m.bumpTexture = this.getMicroNormal();
                m.bumpTexture.level = 0.08;
                return m;
            }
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

    /** Material backed by a canvas you draw on once (optionally with derived normal & roughness maps in PBR). */
    canvas(key, width, height, draw, { alpha = false, gloss = 0.2, emissive = 0, pbrMaps = null } = {}) {
        return this.get(`canvas:${this.pbr}:${key}`, () => {
            const tex = new this.B.DynamicTexture(`tex-${key}`, { width, height }, this.scene, true);
            const ctx = tex.getContext();
            if (alpha) ctx.clearRect(0, 0, width, height);
            draw(ctx, width, height);
            tex.update(true);
            tex.hasAlpha = alpha;
            tex.anisotropicFilteringLevel = this.maxAnisotropy;

            if (this.pbr && !emissive) {
                const m = new this.B.PBRMaterial(`pbr-mat-${key}`, this.scene);
                m.albedoTexture = tex;
                m.metallic = 0.0;
                m.roughness = clamp(0.76 - gloss * 0.56, 0.14, 0.85);
                m.environmentIntensity = 0.9;
                if (alpha) {
                    m.useAlphaFromAlbedoTexture = true;
                    m.transparencyMode = this.B.PBRMaterial.PBRMATERIAL_ALPHABLEND;
                }
                if (pbrMaps && width === height) {
                    const { normalTex, roughTex } = buildMapsFromCanvas(this.B, this.scene, key, ctx, width, {
                        ...pbrMaps,
                        maxAniso: this.maxAnisotropy,
                    });
                    m.bumpTexture = this.track(normalTex);
                    m.bumpTexture.level = pbrMaps.level ?? 0.55;
                    m.metallicTexture = this.track(roughTex);
                    m.useRoughnessFromMetallicTextureAlpha = false;
                    m.useRoughnessFromMetallicTextureGreen = true;
                    m.useMetallnessFromMetallicTextureBlue = false;
                    m.roughness = 1.0; // driven by roughTex green channel
                }
                if (gloss >= 0.35 && m.clearCoat) {
                    m.clearCoat.isEnabled = true;
                    m.clearCoat.intensity = clamp((gloss - 0.25) * 0.9, 0.18, 0.92);
                    m.clearCoat.roughness = clamp(0.28 - gloss * 0.22, 0.06, 0.28);
                    m.clearCoat.indexOfRefraction = 1.52;
                }
                return m;
            }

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
            drawWoodGrain(ctx, w, c, light, seed, 42);
            ctx.globalCompositeOperation = 'multiply';
            drawWoodGrain(ctx, w, '#ffffff', dark, seed + 7, 32);
            ctx.globalCompositeOperation = 'source-over';
        }, {
            gloss: 0.88,
            pbrMaps: { strength: 0.7, level: 0.22, minRough: 0.10, maxRough: 0.26, invertRough: false },
        });
    }

    /** Matte black slate with faint specks and tactile stone relief (Go stones). */
    slate() {
        return this.canvas('slate', 256, 256, (ctx, w) => drawNoise(ctx, w, '#191b1f', '#737b8c', 5, 6500, 0.2), {
            gloss: 0.30,
            pbrMaps: { strength: 1.8, level: 0.48, minRough: 0.44, maxRough: 0.78, invertRough: true },
        });
    }

    /** Clam-shell white: cream with soft wavy growth bands and pearlescent clearcoat (Go stones). */
    shell() {
        return this.canvas('shell', 256, 256, (ctx, w) => {
            ctx.fillStyle = '#f5efe4';
            ctx.fillRect(0, 0, w, w);
            for (let y = 0; y < w; y += 3 + (y % 7)) {
                ctx.strokeStyle = '#d4c6ae';
                ctx.globalAlpha = 0.2 + ((y * 13) % 10) / 36;
                ctx.lineWidth = 1.1;
                ctx.beginPath();
                for (let x = 0; x <= w; x += 8) {
                    const yy = y + Math.sin(x / 19 + y) * 1.5;
                    if (x === 0) ctx.moveTo(x, yy); else ctx.lineTo(x, yy);
                }
                ctx.stroke();
            }
            ctx.globalAlpha = 1;
        }, {
            gloss: 0.78,
            pbrMaps: { strength: 1.1, level: 0.26, minRough: 0.16, maxRough: 0.34, invertRough: true },
        });
    }

    /** Coloured glass: crisp specular sheen, IOR 1.52 clearcoat and Fresnel edge tint. */
    glass(hex) {
        const c = normaliseHex(hex);
        return this.get(`glass:${this.pbr}:${c}`, () => {
            const B = this.B;
            const col = this.color3(c);
            if (this.pbr) {
                const m = new B.PBRMaterial(`pbr-glass-${c}`, this.scene);
                m.albedoColor = col.scale(0.85);
                m.metallic = 0.0;
                m.roughness = 0.05;
                m.indexOfRefraction = 1.52;
                m.alpha = 0.80;
                m.transparencyMode = B.PBRMaterial.PBRMATERIAL_ALPHABLEND;
                m.environmentIntensity = 1.35;
                if (typeof m.metallicF0Factor === 'number') m.metallicF0Factor = 1.0;
                m.emissiveColor = col.scale(0.08);
                if (m.clearCoat) {
                    m.clearCoat.isEnabled = true;
                    m.clearCoat.intensity = 1.0;
                    m.clearCoat.roughness = 0.03;
                    m.clearCoat.indexOfRefraction = 1.54;
                }
                return m;
            }
            const m = new B.StandardMaterial(`glass-${c}`, this.scene);
            m.diffuseColor = col.scale(0.75);
            m.specularColor = new B.Color3(1, 1, 1);
            m.specularPower = 220;
            m.emissiveColor = col.scale(0.22);
            m.opacityFresnelParameters = new B.FresnelParameters({ leftColor: B.Color3.White(), rightColor: new B.Color3(0.55, 0.55, 0.55), power: 2, bias: 0.1 });
            m.emissiveFresnelParameters = new B.FresnelParameters({ leftColor: col.scale(0.7).add(new B.Color3(0.15, 0.15, 0.15)), rightColor: col.scale(0.15), power: 3, bias: 0 });
            return m;
        });
    }

    /** Real hardwood grain with matching tangent-space normal map, pore roughness and satin lacquer clearcoat. */
    wood(name, base, grain, seed, gloss = 0.28) {
        const look = this.boardLook ?? '';
        return this.canvas(`wood:${name}:${look}`, 512, 512, (ctx, w) => drawWoodGrain(ctx, w, woodTone(base, look), woodTone(grain, look), seed, 105), {
            gloss: Math.max(gloss, this.pbr ? 0.42 : gloss),
            pbrMaps: {
                strength: 1.75,
                level: 0.52,
                minRough: clamp(0.46 - gloss * 0.28, 0.18, 0.48),
                maxRough: clamp(0.72 - gloss * 0.24, 0.38, 0.72),
                invertRough: true, // darker grain pores = slightly rougher
            },
        });
    }

    image(url, gloss = 0.3) {
        return this.get(`image:${this.pbr}:${url}`, () => {
            const tex = new this.B.Texture(url, this.scene, false, true);
            tex.anisotropicFilteringLevel = this.maxAnisotropy;
            if (this.pbr) {
                const m = new this.B.PBRMaterial(`pbr-img-${url}`, this.scene);
                m.albedoTexture = tex;
                m.metallic = 0.0;
                m.roughness = clamp(0.75 - gloss * 0.55, 0.16, 0.85);
                return m;
            }
            const m = new this.B.StandardMaterial(`img-${url}`, this.scene);
            m.diffuseTexture = tex;
            m.specularColor = new this.B.Color3(gloss, gloss, gloss);
            return m;
        });
    }

    dispose() {
        for (const m of this.cache.values()) {
            m.diffuseTexture?.dispose();
            m.albedoTexture?.dispose();
            m.dispose();
        }
        this.cache.clear();
        for (const t of this.extraTextures) {
            t?.dispose();
        }
        this.extraTextures = [];
        this.microNormal?.dispose();
        this.microNormal = null;
    }
}
