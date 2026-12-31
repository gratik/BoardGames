// BoardRenderer mixin: quality tiers (Photorealistic PBR / Standard / Simple),
// studio HDR environment, ACES Filmic tone mapping, vignette, post-processing,
// lacquered mirror reflections and soft shadows.

import { QUALITY_TIERS, resolveQualityTier } from './capabilities.js';
import { createStudioEnvironment } from './environment.js';

export const qualityMethods = {
    /**
     * Resolves the active quality tier from user setting + GPU capabilities.
     * Returns true if the material mode (PBR vs Standard) flipped and callers must rebuild geometry.
     */
    syncTier() {
        const tier = resolveQualityTier(this.gfx?.quality ?? QUALITY_TIERS.AUTO, this.caps);
        const prev = this.activeTier;
        this.activeTier = tier;
        const isPhoto = tier === QUALITY_TIERS.PHOTO;
        const isSimple = tier === QUALITY_TIERS.SIMPLE;

        const matFlipped = this.mats.setPbr(isPhoto, this.caps?.maxAnisotropy);
        this.applyEnvironmentAndPost(isPhoto, isSimple);

        // Simple mode turns off blur layers and caps render scaling for smooth low-end frame rates.
        if (this.glow) this.glow.isEnabled = !isSimple;
        if (this.highlight) this.highlight.isEnabled = !isSimple;
        if (this.sun) this.sun.shadowEnabled = !isSimple && !!this.gfx.shadows;
        if (!this.preview && this.engine) {
            if (isSimple) {
                this.engine.setHardwareScalingLevel(1.25);
            } else if (isPhoto) {
                const dpr = Math.min(window.devicePixelRatio || 1, 2);
                this.engine.setHardwareScalingLevel(1 / dpr);
            } else {
                this.engine.setHardwareScalingLevel(1);
            }
        }

        if (prev !== tier && !this.preview) {
            const reason = this.gfx?.quality === QUALITY_TIERS.AUTO ? (this.caps?.reason ?? '') : '';
            this.invoke('NotifyQualityTierChanged', tier, reason);
        }
        return matFlipped;
    },

    applyEnvironmentAndPost(isPhoto, isSimple) {
        const B = this.B;
        const scene = this.scene;
        if (!scene) return;

        // Studio HDR environment (IBL) for realistic PBR wood sheen, brass, marble, slate and glass.
        if (isPhoto) {
            if (!this.studioEnv) {
                try {
                    this.studioEnv = createStudioEnvironment(B, scene, this.caps, 128);
                } catch (err) {
                    console.warn('[board3d] studio environment unavailable:', err);
                    this.studioEnv = null;
                }
            }
            scene.environmentTexture = this.studioEnv;
            scene.environmentIntensity = 0.72;
            // Let PBR studio IBL handle warm-to-cool ambient bounce cleanly without washing out contrast.
            if (this.hemi) this.hemi.intensity = 0.30;
            if (this.sun) this.sun.intensity = 1.05;
            if (this.rim) this.rim.intensity = 0.34;
            scene.ambientColor = new B.Color3(0.06, 0.06, 0.08);
        } else {
            scene.environmentTexture = null;
            scene.environmentIntensity = 1.0;
            if (this.studioEnv) {
                this.studioEnv.dispose();
                this.studioEnv = null;
            }
            if (this.hemi) this.hemi.intensity = isSimple ? 0.85 : 0.55;
            if (this.sun) this.sun.intensity = isSimple ? 1.0 : 0.95;
            if (this.rim) this.rim.intensity = isSimple ? 0.22 : 0.22;
            scene.ambientColor = new B.Color3(0.25, 0.25, 0.28);
        }

        // ACES Filmic tone mapping + gentle warm vignette in Photorealistic 3D mode.
        // High-contrast accessibility palette disables vignette so every edge stays uniformly lit.
        const highContrast = this.gfx?.palette === 'highContrast';
        const ipc = scene.imageProcessingConfiguration;
        if (ipc) {
            ipc.isEnabled = isPhoto;
            if (isPhoto) {
                ipc.toneMappingEnabled = true;
                ipc.toneMappingType = B.ImageProcessingConfiguration.TONEMAPPING_ACES;
                ipc.exposure = highContrast ? 1.08 : 1.02;
                ipc.contrast = highContrast ? 1.12 : 1.08;
                ipc.vignetteEnabled = !highContrast;
                ipc.vignetteWeight = 1.05;
                ipc.vignetteCameraFov = 0.65;
                ipc.vignetteColor = new B.Color4(0.04, 0.03, 0.025, 0);
                ipc.vignetteBlendMode = B.ImageProcessingConfiguration.VIGNETTEBLENDMODE_MULTIPLY;
            } else {
                ipc.toneMappingEnabled = false;
                ipc.vignetteEnabled = false;
                ipc.exposure = 1.0;
                ipc.contrast = 1.0;
            }
        }

        // Crisp FXAA + subtle sharpen in live Photorealistic 3D mode on WebGL2.
        const wantPipeline = isPhoto && !this.preview && !!this.caps?.webgl2 && typeof B.DefaultRenderingPipeline === 'function';
        if (wantPipeline && !this.pipeline && this.camera) {
            try {
                const pipe = new B.DefaultRenderingPipeline('photo-pipe', false, scene, [this.camera]);
                pipe.samples = 1;
                pipe.fxaaEnabled = true;
                pipe.bloomEnabled = false; // GlowLayer already handles opt-in glows cleanly
                pipe.sharpenEnabled = true;
                pipe.sharpen.edgeAmount = 0.14;
                pipe.sharpen.colorAmount = 1.0;
                this.pipeline = pipe;
            } catch (err) {
                console.warn('[board3d] post-processing pipeline unavailable:', err);
                this.pipeline = null;
            }
        } else if (!wantPipeline && this.pipeline) {
            this.pipeline.dispose();
            this.pipeline = null;
        }
    },

    // ── High quality: lacquered, reflective board and soft shadows ───

    syncQuality() {
        const B = this.B;
        const isSimple = this.activeTier === QUALITY_TIERS.SIMPLE;
        const isPhoto = this.activeTier === QUALITY_TIERS.PHOTO;
        const hq = !isSimple && (!!this.gfx.highQuality || isPhoto);
        const wantMirror = !isSimple && !!this.gfx.highQuality;
        const sg = this.shadows;
        if (sg && hq !== this.softShadows) {
            this.softShadows = hq;
            const usePcss = hq && !!this.caps?.webgl2 && !this.caps?.software;
            sg.usePercentageCloserFiltering = !usePcss;
            sg.useContactHardeningShadow = usePcss;
            sg.contactHardeningLightSizeUVRatio = 0.032;
            sg.filteringQuality = hq ? B.ShadowGenerator.QUALITY_HIGH : B.ShadowGenerator.QUALITY_MEDIUM;
            sg.setDarkness(isPhoto ? 0.28 : hq ? 0.24 : 0.30);
        }
        const key = `${this.layoutKey}|${this.activeTier}|${wantMirror && !this.board.vertical}`;
        if (key === this.qualityKey) return;
        this.qualityKey = key;
        this.clearReflections();
        if (!wantMirror || this.board.vertical) return;

        // The playing surface: flat, wide board meshes whose top is level with the cells.
        const keys = [...this.board.cells.keys()];
        if (keys.length === 0) return;
        const y = this.cellPos(keys[0]).y;
        const mirror = new B.MirrorTexture('board-mirror', isPhoto ? 1024 : 512, this.scene, true);
        mirror.mirrorPlane = B.Plane.FromPositionAndNormal(new B.Vector3(0, y, 0), new B.Vector3(0, -1, 0));
        mirror.renderListPredicate = m => !!m.metadata?.pieceRoot && m.isEnabled() && m.isVisible;
        mirror.level = isPhoto ? 0.24 : 0.26;
        mirror.adaptiveBlurKernel = 20;
        this.mirror = mirror;
        for (const m of this.board.root.getChildMeshes()) {
            const mat = m.material;
            const isStd = mat instanceof B.StandardMaterial && !mat.disableLighting;
            const isPbr = mat instanceof B.PBRMaterial && !mat.disableLighting;
            if ((!isStd && !isPbr) || m.name.startsWith('tray')) continue;
            m.computeWorldMatrix(true);
            const bb = m.getBoundingInfo().boundingBox;
            const ext = bb.extendSizeWorld;
            if (Math.abs(bb.maximumWorld.y - y) > 0.06 || ext.x * ext.z * 4 < 0.8) continue;
            const lacquer = mat.clone(`${mat.name}-lacquer`);
            // clone() copies textures, and a copied canvas texture is never ready: share the originals.
            const slots = isPbr
                ? ['albedoTexture', 'bumpTexture', 'metallicTexture', 'emissiveTexture', 'opacityTexture']
                : ['diffuseTexture', 'emissiveTexture', 'bumpTexture', 'opacityTexture', 'specularTexture'];
            for (const slot of slots) {
                if (lacquer[slot] !== mat[slot]) { lacquer[slot]?.dispose(); lacquer[slot] = mat[slot]; }
            }
            lacquer.reflectionTexture = mirror;
            if (isPbr) {
                if (lacquer.clearCoat) {
                    lacquer.clearCoat.isEnabled = true;
                    lacquer.clearCoat.intensity = Math.max(lacquer.clearCoat.intensity ?? 0, 0.72);
                    lacquer.clearCoat.roughness = 0.08;
                }
            } else {
                lacquer.specularColor = new B.Color3(0.45, 0.45, 0.45);
                lacquer.specularPower = 120;
            }
            m.material = lacquer;
            this.reflected.push([m, mat, lacquer]);
        }
    },

    clearReflections() {
        for (const [m, original, lacquer] of this.reflected) {
            if (!m.isDisposed()) m.material = original;
            lacquer.reflectionTexture = null;
            lacquer.dispose(false, false);
        }
        this.reflected = [];
        this.mirror?.dispose();
        this.mirror = null;
    },

    disposeQuality() {
        this.clearReflections();
        if (this.pipeline) {
            this.pipeline.dispose();
            this.pipeline = null;
        }
        if (this.studioEnv) {
            if (this.scene) this.scene.environmentTexture = null;
            this.studioEnv.dispose();
            this.studioEnv = null;
        }
    },
};
