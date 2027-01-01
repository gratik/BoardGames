// Detects WebGL / GPU capabilities so the renderer picks the best quality tier automatically
// and falls back smoothly to simpler graphics on low-power or software-rendered devices.

const SOFTWARE_RE = /swiftshader|llvmpipe|software|basic render driver|subzero|mesa offscreen|warp/i;

export const QUALITY_TIERS = Object.freeze({
    AUTO: 'auto',
    PHOTO: 'photo',
    STANDARD: 'standard',
    SIMPLE: 'simple',
});

/**
 * Inspects an active Babylon engine and browser environment.
 * Returns { webgl2, software, maxTextureSize, maxAnisotropy, halfFloat, floatTex, memory, cores, autoTier, reason }.
 */
export function detectCapabilities(engine) {
    const gl = engine?._gl ?? null;
    const caps = engine?.getCaps?.() ?? {};
    const webgl2 = !!(engine?.webGLVersion >= 2);
    const maxTextureSize = caps.maxTextureSize ?? (gl ? gl.getParameter(gl.MAX_TEXTURE_SIZE) : 1024);
    const maxAnisotropy = Math.min(caps.maxAnisotropy ?? 1, 16);
    const halfFloat = !!(caps.textureHalfFloatRender || caps.textureHalfFloat || webgl2);
    const floatTex = !!(caps.textureFloat && caps.textureFloatLinearFiltering);

    let renderer = '';
    if (gl) {
        try {
            const dbg = gl.getExtension('WEBGL_debug_renderer_info');
            if (dbg) renderer = String(gl.getParameter(dbg.UNMASKED_RENDERER_WEBGL) ?? '');
            else renderer = String(gl.getParameter(gl.RENDERER) ?? '');
        } catch {
            renderer = '';
        }
    }
    const software = SOFTWARE_RE.test(renderer);
    const memory = typeof navigator !== 'undefined' ? (navigator.deviceMemory ?? null) : null;
    const cores = typeof navigator !== 'undefined' ? (navigator.hardwareConcurrency ?? null) : null;
    const saveData = typeof navigator !== 'undefined' && !!navigator.connection?.saveData;

    let autoTier = QUALITY_TIERS.PHOTO;
    let reason = 'hardware WebGL2 GPU detected';

    if (!webgl2 || maxTextureSize < 2048 || saveData || (memory !== null && memory <= 2) || (cores !== null && cores <= 2)) {
        autoTier = QUALITY_TIERS.SIMPLE;
        reason = !webgl2 ? 'WebGL1 only'
            : maxTextureSize < 2048 ? `low max texture size (${maxTextureSize})`
            : saveData ? 'data-saver enabled'
            : 'low-memory or low-core device';
    } else if (software || maxTextureSize < 4096 || (memory !== null && memory <= 4)) {
        autoTier = QUALITY_TIERS.STANDARD;
        reason = software ? 'software renderer'
            : maxTextureSize < 4096 ? `limited texture size (${maxTextureSize})`
            : 'modest device memory';
    }

    return { webgl2, software, renderer, maxTextureSize, maxAnisotropy, halfFloat, floatTex, memory, cores, autoTier, reason };
}

/** Resolves a requested quality setting ('auto' | 'photo' | 'standard' | 'simple') against device capabilities. */
export function resolveQualityTier(requested, caps) {
    if (requested === QUALITY_TIERS.PHOTO || requested === QUALITY_TIERS.STANDARD || requested === QUALITY_TIERS.SIMPLE) {
        return requested;
    }
    return caps?.autoTier ?? QUALITY_TIERS.STANDARD;
}

/** Friendly label for the active quality tier. */
export function qualityTierLabel(tier) {
    switch (tier) {
        case QUALITY_TIERS.PHOTO: return 'Photorealistic 3D';
        case QUALITY_TIERS.SIMPLE: return 'Simple 3D (fast)';
        default: return 'Standard 3D';
    }
}

/** Formats a compact diagnostic string explaining GPU/WebGL capability detection. */
export function formatCapabilitySummary(caps) {
    if (!caps) return 'unknown capabilities';
    const gl = caps.webgl2 ? 'WebGL2' : 'WebGL1';
    const kind = caps.software ? 'software' : 'hardware';
    const tex = caps.maxTextureSize ? `${caps.maxTextureSize}px` : 'n/a';
    const mem = caps.memory != null ? `${caps.memory}GB` : 'n/a';
    const cores = caps.cores != null ? `${caps.cores}c` : 'n/a';
    return `${gl} (${kind}) · maxTex=${tex} · mem=${mem} · cpu=${cores} → ${caps.autoTier} (${caps.reason})`;
}

/** Probes browser WebGPU availability cleanly without throwing or requesting a heavy device upfront. */
export async function detectWebGpu() {
    if (typeof navigator === 'undefined' || !navigator.gpu || typeof navigator.gpu.requestAdapter !== 'function') {
        return { supported: false, reason: 'navigator.gpu unavailable' };
    }
    try {
        const adapter = await navigator.gpu.requestAdapter({ powerPreference: 'high-performance' });
        if (!adapter) return { supported: false, reason: 'no WebGPU adapter' };
        return { supported: true, reason: 'hardware WebGPU adapter available' };
    } catch (err) {
        return { supported: false, reason: err?.message || 'WebGPU probe failed' };
    }
}
