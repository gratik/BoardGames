// BoardRenderer mixin: capture trays beside the board.

export const trayMethods = {
    // ── Capture trays ───────────────────────────────────────────────

    /**
     * Two wooden trays beside the board. Pieces X has taken sit in the right-hand tray starting
     * at X's end of the board; pieces O has taken sit in the left-hand tray from O's end.
     * The trays belong to the board, so the camera frames them too. On a phone they lie along each
     * player's edge of the board instead, so the board can fill the width.
     */
    buildTrays() {
        const B = this.B;
        const box = this.boardBounds();
        if (!box) return null;
        const keys = [...this.board.cells.keys()];
        const first = this.cellPos(Math.min(...keys)), last = this.cellPos(Math.max(...keys));
        const y = first.y;
        const across = this.smallCanvas();
        const length = (across ? box.max.x - box.min.x : box.max.z - box.min.z) - 0.2;
        const mat = this.mats.wood('tray', '#4a2f1b', '#2e1c0f', 11, 0.35);
        const felt = this.mats.plastic('#1f3b2d', { gloss: 0.05 });
        const make = (name, x, z) => {
            const tray = B.MeshBuilder.CreateBox(name, { width: across ? length : 1.05, depth: across ? 1.05 : length, height: 0.14 }, this.scene);
            tray.position.set(x, y - 0.07, z);
            tray.material = mat;
            tray.receiveShadows = true;
            tray.isPickable = false;
            tray.parent = this.board.root;
            const lining = B.MeshBuilder.CreateGround(name + '-felt', { width: across ? length - 0.2 : 0.85, height: across ? 0.85 : length - 0.2 }, this.scene);
            lining.position.set(x, y + 0.002, z);
            lining.material = felt;
            lining.receiveShadows = true;
            lining.isPickable = false;
            lining.parent = this.board.root;
            this.shadows.addShadowCaster(tray);
        };
        // Direction from each player's end of the board towards the middle.
        const towardsO = Math.sign(first.z - last.z) || 1;
        if (across) {
            const near = box.min.z - 0.75, far = box.max.z + 0.75;
            const xEdge = towardsO > 0 ? near : far, oEdge = towardsO > 0 ? far : near;
            make('tray-x', box.center.x, xEdge);
            make('tray-o', box.center.x, oEdge);
            const start = box.min.x + 0.35;
            return {
                y, length, across,
                2: { z: xEdge, from: start, dir: 1 },
                1: { z: oEdge, from: start, dir: 1 },
            };
        }
        const right = box.max.x + 0.75, left = box.min.x - 0.75;
        make('tray-x', right, box.center.z);
        make('tray-o', left, box.center.z);
        return {
            y, length,
            // Pieces O lost were taken by X: X's tray.
            2: { x: right, from: last.z, dir: towardsO },
            1: { x: left, from: first.z, dir: -towardsO },
        };
    },

    traySlot(lostBy, k, n) {
        const t = this.trays[lostBy];
        const span = this.trays.length - 0.5;
        const step = Math.min(0.62, span / Math.max(n, 1));
        const start = t.from - t.dir * 0.15; // a little in from the board's end
        const along = start + t.dir * (k * step);
        return this.trays.across ? new this.B.Vector3(along + 0.15, this.trays.y, t.z) : new this.B.Vector3(t.x, this.trays.y, along);
    },

    clearTrays() {
        for (const t of this.trayPieces) t.node.dispose(false, false);
        this.trayPieces = [];
        this.trayKey = '';
    },

    /**
     * Sets out the lost pieces listed in the state. With <paramref name="animate"/>, pieces that
     * weren't there before wait (hidden) for the captured piece to fly in (see animateCapture).
     */
    syncTrays(state, animate) {
        if (!this.trays) return;
        const list = state.captured ?? [];
        const key = list.map(c => c.owner + c.piece).join(',');
        if (key === this.trayKey) return;
        const had = new Map();
        for (const t of this.trayPieces) had.set(t.owner + t.piece, (had.get(t.owner + t.piece) ?? 0) + 1);
        for (const t of this.trayPieces) t.node.dispose(false, false);
        this.trayPieces = [];
        this.trayKey = key;

        for (const owner of [1, 2]) {
            const mine = list.filter(c => c.owner === owner);
            mine.forEach((c, k) => {
                const node = this.factory.create(state.game, c.piece, owner, '');
                if (!node) return;
                node.scaling.scaleInPlace(0.55);
                node.position.copyFrom(this.traySlot(owner, k, mine.length));
                node.getChildMeshes().forEach(m => { m.isPickable = false; this.shadows.addShadowCaster(m); });
                node.parent = this.trayRoot;
                const id = owner + c.piece;
                const known = had.get(id) ?? 0;
                const pending = animate && known === 0;
                if (known > 0) had.set(id, known - 1);
                if (pending) node.setEnabled(false);
                this.trayPieces.push({ owner, piece: c.piece, node, pending });
            });
        }
    },

    /** A tray place waiting for this captured piece (same owner, preferably the same kind). */
    claimTraySlot(e) {
        const open = this.trayPieces.filter(t => t.pending && t.owner === e.owner);
        const slot = open.find(t => t.piece === e.piece) ?? open[0];
        if (slot) slot.pending = false;
        return slot;
    },

    /** Shows any tray piece whose captured piece never flew in (e.g. several changes at once). */
    releaseTrayPieces() {
        for (const t of this.trayPieces) {
            if (t.pending) { t.pending = false; t.node.setEnabled(true); }
        }
    },
};
