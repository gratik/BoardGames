// BoardRenderer mixin: automatic graphics quality.
//
// Measures the frame rate once the scene has settled. When two measuring windows in a row come in
// under TARGET_FPS, it turns down one thing at a time, cheapest loss first: high quality (mirror
// reflections), Photorealistic PBR → Standard 3D, particles and effects, shadows, Standard → Simple 3D
// (each a saved setting, changed through Blazor so the UI shows it), then render resolution (this
// session only). Measuring starts again when the game changes; it stops once the board runs smoothly
// or nothing is left to turn down.

import { QUALITY_TIERS } from './capabilities.js';

const TARGET_FPS = 30;
const WINDOW_MS = 3000;   // one measuring window
const SETTLE_MS = 2500;   // ignore the fly-in, shader compiles and backdrop building
const SMOOTH_WINDOWS = 2; // this many good windows in a row and it stops measuring

export const autoQualityMethods = {
    resetAutoQuality() {
        this.aq = { from: performance.now() + SETTLE_MS, frames: 0, time: 0, slow: 0, good: 0, done: false };
    },

    tickAutoQuality(dt) {
        const aq = this.aq;
        if (!aq || aq.done || this.preview || !this.gfx?.autoQuality) return;
        if (document.hidden || performance.now() < aq.from) return;
        // A long gap (tab switch, debugger) says nothing about the device.
        if (dt > 1000) { aq.frames = aq.time = 0; return; }
        aq.frames++;
        aq.time += dt;
        if (aq.time < WINDOW_MS) return;

        const fps = (aq.frames * 1000) / aq.time;
        aq.frames = aq.time = 0;
        if (fps >= TARGET_FPS) {
            aq.slow = 0;
            if (++aq.good >= SMOOTH_WINDOWS) aq.done = true;
            return;
        }
        aq.good = 0;
        if (++aq.slow < 2) return;
        aq.slow = 0;
        if (!this.lowerQuality(fps)) aq.done = true;
        else aq.from = performance.now() + SETTLE_MS; // let the change take effect, then measure again
    },

    /** Turns down the next thing; false when there is nothing left to turn down. */
    lowerQuality(fps) {
        const step = this.gfx.highQuality ? 'highQuality'
            : this.activeTier === QUALITY_TIERS.PHOTO ? 'quality:standard'
            : this.gfx.effects ? 'effects'
            : this.gfx.shadows ? 'shadows'
            : this.activeTier === QUALITY_TIERS.STANDARD ? 'quality:simple'
            : null;
        if (step) {
            console.info(`[board3d] ${fps.toFixed(0)} fps: stepping down (${step})`);
            // Apply it now too, so the next window measures the lighter scene without a round trip.
            if (step === 'quality:standard' || step === 'quality:simple') {
                const nextTier = step.split(':')[1];
                this.gfx.quality = nextTier;
                if (this.syncTier() && this.state) {
                    this.layoutKey = null;
                    this.apply(this.state);
                } else {
                    this.syncQuality();
                }
            } else {
                this.gfx[step] = false;
                if (step === 'shadows') this.sun.shadowEnabled = false;
                if (step === 'highQuality') this.syncQuality();
                if (step === 'effects') this.clearEffects?.();
            }
            this.invoke('OnAutoQualityLowered', step);
            return true;
        }
        const level = this.engine.getHardwareScalingLevel();
        if (level < 1.5) {
            console.info(`[board3d] ${fps.toFixed(0)} fps: lowering render resolution`);
            this.engine.setHardwareScalingLevel(level * 1.4);
            return true;
        }
        return false;
    },
};
