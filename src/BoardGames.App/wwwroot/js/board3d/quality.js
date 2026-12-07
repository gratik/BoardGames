// BoardRenderer mixin: high-quality mode (reflections, shadows).

export const qualityMethods = {
    // ── High quality: lacquered, reflective board and soft shadows ───

    syncQuality() {
        const B = this.B;
        const hq = !!this.gfx.highQuality;
        const sg = this.shadows;
        if (hq !== this.softShadows) {
            this.softShadows = hq;
            sg.usePercentageCloserFiltering = !hq;
            sg.useContactHardeningShadow = hq;
            sg.contactHardeningLightSizeUVRatio = 0.035;
            sg.filteringQuality = hq ? B.ShadowGenerator.QUALITY_HIGH : B.ShadowGenerator.QUALITY_MEDIUM;
            sg.setDarkness(hq ? 0.24 : 0.3);
        }
        const key = `${this.layoutKey}|${hq && !this.board.vertical}`;
        if (key === this.qualityKey) return;
        this.qualityKey = key;
        this.clearReflections();
        if (!hq || this.board.vertical) return;

        // The playing surface: flat, wide board meshes whose top is level with the cells.
        const keys = [...this.board.cells.keys()];
        const y = this.cellPos(keys[0]).y;
        const mirror = new B.MirrorTexture('board-mirror', 1024, this.scene, true);
        mirror.mirrorPlane = B.Plane.FromPositionAndNormal(new B.Vector3(0, y, 0), new B.Vector3(0, -1, 0));
        mirror.renderListPredicate = m => !!m.metadata?.pieceRoot && m.isEnabled() && m.isVisible;
        mirror.level = 0.26;
        mirror.adaptiveBlurKernel = 20;
        this.mirror = mirror;
        for (const m of this.board.root.getChildMeshes()) {
            const mat = m.material;
            if (!(mat instanceof B.StandardMaterial) || mat.disableLighting || m.name.startsWith('tray')) continue;
            m.computeWorldMatrix(true);
            const bb = m.getBoundingInfo().boundingBox;
            const ext = bb.extendSizeWorld;
            if (Math.abs(bb.maximumWorld.y - y) > 0.06 || ext.x * ext.z * 4 < 0.8) continue;
            const lacquer = mat.clone(`${mat.name}-lacquer`);
            // clone() copies textures, and a copied canvas texture is never ready: share the originals.
            for (const slot of ['diffuseTexture', 'emissiveTexture', 'bumpTexture', 'opacityTexture', 'specularTexture']) {
                if (lacquer[slot] !== mat[slot]) { lacquer[slot]?.dispose(); lacquer[slot] = mat[slot]; }
            }
            lacquer.reflectionTexture = mirror;
            lacquer.specularColor = new B.Color3(0.45, 0.45, 0.45);
            lacquer.specularPower = 120;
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

    /** Themed surroundings: rebuilt only when the game, the board size or the graphics switches change. */
};
