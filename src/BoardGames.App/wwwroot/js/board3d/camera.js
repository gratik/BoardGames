// BoardRenderer mixin: camera framing and fly-to moves.

import { ease } from './tween.js';

export const cameraMethods = {
    // ── Camera ──────────────────────────────────────────────────────

    /** World-space bounding box of the board (excluding the Connect Four table top). */
    boardBounds() {
        const B = this.B;
        let min = new B.Vector3(Infinity, Infinity, Infinity);
        let max = new B.Vector3(-Infinity, -Infinity, -Infinity);
        for (const m of this.board.root.getChildMeshes()) {
            if (m.name === 'c4-table' || m.name.startsWith('ts-pick') || m.unframed) continue;
            m.computeWorldMatrix(true);
            const bb = m.getBoundingInfo().boundingBox;
            min = B.Vector3.Minimize(min, bb.minimumWorld);
            max = B.Vector3.Maximize(max, bb.maximumWorld);
        }
        if (!Number.isFinite(min.x)) return null;
        return { min, max, center: B.Vector3.Center(min, max) };
    },

    /** The board's bounds plus headroom for tall pieces: what the camera must keep in view. */
    framingBox() {
        const box = this.boardBounds();
        if (!box) return null;
        const min = box.min.clone(), max = box.max.clone();
        if (!this.board.vertical) max.y += this.smallCanvas() ? 0.3 : 0.8; // room for tall pieces
        return { min, max, center: this.B.Vector3.Center(min, max) };
    },

    /** A phone's near-square canvas, where the board needs every pixel. */
    smallCanvas() {
        return !this.preview && this.canvas.clientWidth > 0 && this.canvas.clientWidth <= 600;
    },

    /**
     * The angle the board opens at. On a phone the width decides a flat board's size and the height goes
     * spare, so look from higher up: the rows come out taller, and easier to tap.
     */
    homeAngles() {
        const { alpha, beta } = this.board.camera;
        const steeper = this.smallCanvas() && !this.board.vertical && beta >= 0.6 && beta <= 0.9;
        return { alpha, beta: steeper ? beta * 0.72 : beta };
    },

    /** Refits the distance of the camera move in progress for the canvas's current shape. */
    refitCameraGoal() {
        const goal = this.cameraGoal, frame = this.framingBox();
        if (!goal || !frame) return;
        const radius = this.fitDistance(frame.min, frame.max, frame.center, goal.alpha, goal.beta);
        if (this.home && Math.abs(this.home.alpha - goal.alpha) < 1e-6 && Math.abs(this.home.beta - goal.beta) < 1e-6)
            this.home = { ...this.home, radius, target: frame.center };
        this.camera.lowerRadiusLimit = Math.min(this.camera.lowerRadiusLimit ?? radius, radius * 0.45);
        this.camera.upperRadiusLimit = Math.max(this.camera.upperRadiusLimit ?? radius, radius * 1.8);
        this.moveCamera({ ...goal, radius, target: frame.center }, 350);
    },

    frameCamera(animate, keepAngles = false) {
        if (!this.board || !this.camera) return;
        const frame = this.framingBox();
        if (!frame) return;
        const { min, max, center } = frame;
        const cam = this.camera;
        // keepAngles (resize): refit distance for the new aspect ratio but leave the user's orbit alone.
        const angles = keepAngles ? { alpha: cam.alpha, beta: cam.beta } : this.homeAngles();
        const home = this.homeAngles();
        const dist = this.fitDistance(min, max, center, angles.alpha, angles.beta);
        const homeDist = keepAngles ? this.fitDistance(min, max, center, home.alpha, home.beta) : dist;
        cam.lowerRadiusLimit = Math.min(dist, homeDist) * 0.45;
        cam.upperRadiusLimit = Math.max(dist, homeDist) * 1.8;
        this.home = { ...home, radius: homeDist, target: center };
        const view = { ...angles, radius: dist, target: center };
        if (animate) this.moveCamera(view, 600);
        else {
            this.tweens.cancelOwner('camera');
            this.cameraGoal = null;
            cam.alpha = view.alpha; cam.beta = view.beta; cam.radius = view.radius;
            // cloneAlphaBetaRadius: keep the angles and distance just set (by default setTarget
            // keeps the old camera position and recomputes them, undoing the fit).
            cam.setTarget(view.target.clone(), false, false, true);
        }
    },

    /** A new game: fade the canvas in while the camera swoops down from high and wide to its home view. */
    flyIn() {
        this.frameCamera(false);
        if (!this.gfx.animations || this.gfx.reduceMotion || !this.home) return;
        const cam = this.camera, home = this.home;
        cam.alpha = home.alpha + 0.85;
        cam.beta = Math.max(0.12, home.beta - 0.45);
        cam.radius = Math.min(home.radius * 1.7, cam.upperRadiusLimit ?? Infinity);
        cam.setTarget(home.target.clone(), false, false, true);
        this.moveCamera({ ...home }, 1150, ease.outCubic);
        const style = this.canvas.style;
        style.transition = 'none';
        style.opacity = '0';
        requestAnimationFrame(() => requestAnimationFrame(() => {
            style.transition = 'opacity 450ms ease-out';
            style.opacity = '1';
        }));
    },

    /** Smallest orbit radius at which every corner of the box is inside the view frustum. */
    fitDistance(min, max, center, alpha, beta) {
        const B = this.B, cam = this.camera;
        const aspect = this.engine.getAspectRatio(cam) || 1;
        const tanV = Math.tan(cam.fov / 2);
        const tanH = tanV * aspect;
        const toCam = new B.Vector3(Math.cos(alpha) * Math.sin(beta), Math.cos(beta), Math.sin(alpha) * Math.sin(beta));
        const forward = toCam.scale(-1);
        const right = B.Vector3.Cross(B.Vector3.Up(), forward).normalize();
        const up = B.Vector3.Cross(forward, right).normalize();
        let d = 1;
        for (const x of [min.x, max.x]) for (const y of [min.y, max.y]) for (const z of [min.z, max.z]) {
            const p = new B.Vector3(x, y, z).subtractInPlace(center);
            const depth = B.Vector3.Dot(p, forward);
            d = Math.max(d,
                Math.abs(B.Vector3.Dot(p, right)) / tanH - depth,
                Math.abs(B.Vector3.Dot(p, up)) / tanV - depth);
        }
        return d * (this.smallCanvas() ? 1.01 : 1.06);
    },

    moveCamera(view, duration, easing = ease.inOutCubic) {
        if (!view) return;
        const B = this.B, cam = this.camera;
        if (!this.gfx?.animations) duration = 1;
        const from = { alpha: cam.alpha, beta: cam.beta, radius: cam.radius, target: cam.target.clone() };
        // take the short way round
        let dAlpha = view.alpha - from.alpha;
        dAlpha = Math.atan2(Math.sin(dAlpha), Math.cos(dAlpha));
        this.tweens.cancelOwner('camera');
        this.cameraGoal = view;
        this.tweens.add({
            owner: 'camera', duration, easing,
            done: () => { if (this.cameraGoal === view) this.cameraGoal = null; },
            update: t => {
                cam.alpha = from.alpha + dAlpha * t;
                cam.beta = from.beta + (view.beta - from.beta) * t;
                cam.radius = from.radius + (view.radius - from.radius) * t;
                cam.setTarget(B.Vector3.Lerp(from.target, view.target, t), false, false, true);
            },
        });
    },
};
