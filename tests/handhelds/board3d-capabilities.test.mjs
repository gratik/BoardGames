import test from 'node:test';
import assert from 'node:assert/strict';
import {
    detectCapabilities,
    resolveQualityTier,
    qualityTierLabel,
    formatCapabilitySummary,
    QUALITY_TIERS,
} from '../../src/BoardGames.App/wwwroot/js/board3d/capabilities.js';
import { STUDIO_PRESETS, isStudioPreset } from '../../src/BoardGames.App/wwwroot/js/board3d/environment.js';

function fakeEngine({ webGLVersion = 2, maxTextureSize = 8192, maxAnisotropy = 16, renderer = 'NVIDIA GeForce RTX 4070', textureFloat = true, textureFloatLinearFiltering = true } = {}) {
    return {
        webGLVersion,
        getCaps: () => ({ maxTextureSize, maxAnisotropy, textureFloat, textureFloatLinearFiltering }),
        _gl: {
            MAX_TEXTURE_SIZE: 0x0d33,
            RENDERER: 0x1f01,
            getExtension: (name) => name === 'WEBGL_debug_renderer_info' ? { UNMASKED_RENDERER_WEBGL: 0x9246 } : null,
            getParameter: (p) => p === 0x9246 ? renderer : maxTextureSize,
        },
    };
}

test('hardware WebGL2 GPU resolves to photorealistic tier', () => {
    const caps = detectCapabilities(fakeEngine());
    assert.equal(caps.webgl2, true);
    assert.equal(caps.software, false);
    assert.equal(caps.autoTier, QUALITY_TIERS.PHOTO);
    assert.equal(resolveQualityTier('auto', caps), QUALITY_TIERS.PHOTO);
});

test('SwiftShader software renderer falls back to standard tier', () => {
    const caps = detectCapabilities(fakeEngine({ renderer: 'ANGLE (Google, Vulkan 1.3.0 (SwiftShader Device))' }));
    assert.equal(caps.software, true);
    assert.equal(caps.autoTier, QUALITY_TIERS.STANDARD);
    assert.match(caps.reason, /software/i);
});

test('WebGL1 or low maxTextureSize falls back to simple tier', () => {
    const w1 = detectCapabilities(fakeEngine({ webGLVersion: 1 }));
    assert.equal(w1.autoTier, QUALITY_TIERS.SIMPLE);
    const small = detectCapabilities(fakeEngine({ maxTextureSize: 1024 }));
    assert.equal(small.autoTier, QUALITY_TIERS.SIMPLE);
});

test('explicit quality overrides auto detection', () => {
    const caps = detectCapabilities(fakeEngine({ renderer: 'SwiftShader' }));
    assert.equal(resolveQualityTier('photo', caps), QUALITY_TIERS.PHOTO);
    assert.equal(resolveQualityTier('simple', caps), QUALITY_TIERS.SIMPLE);
    assert.equal(resolveQualityTier('standard', caps), QUALITY_TIERS.STANDARD);
});

test('labels and capability summary are human readable', () => {
    assert.equal(qualityTierLabel('photo'), 'Photorealistic 3D');
    assert.equal(qualityTierLabel('standard'), 'Standard 3D');
    assert.equal(qualityTierLabel('simple'), 'Simple 3D (fast)');
    const summary = formatCapabilitySummary(detectCapabilities(fakeEngine()));
    assert.match(summary, /WebGL2 \(hardware\)/);
    assert.match(summary, /8192px/);
});

test('studio environment presets are valid and finite', () => {
    assert.equal(isStudioPreset('warm'), true);
    assert.equal(isStudioPreset('daylight'), true);
    assert.equal(isStudioPreset('cool'), true);
    assert.equal(isStudioPreset('neon'), false);
    for (const preset of Object.values(STUDIO_PRESETS)) {
        assert.ok(preset.r > 0.5 && preset.g > 0.5 && preset.b > 0.5);
    }
});
