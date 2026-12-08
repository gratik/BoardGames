// BoardRenderer mixin: piece animations, landing feel and particles.

import { ease } from './tween.js';
import { normaliseHex } from './materials.js';

export const landingMethods = {
    // ── Landing feel ────────────────────────────────────────────────

    /** A soft puff of dust where a piece lands. */
    dust(pos) {
        if (!this.gfx.effects || this.board.vertical) return;
        const B = this.B;
        const ps = new B.ParticleSystem('dust', 26, this.scene);
        ps.particleTexture = this.flare;
        ps.emitter = pos.add(new B.Vector3(0, 0.04, 0));
        ps.createCylinderEmitter(0.32, 0.02, 0.05, 0);
        ps.direction1 = new B.Vector3(-1, 0.25, -1);
        ps.direction2 = new B.Vector3(1, 0.6, 1);
        ps.color1 = new B.Color4(0.92, 0.88, 0.8, 0.5);
        ps.color2 = new B.Color4(0.75, 0.7, 0.62, 0.35);
        ps.colorDead = new B.Color4(0.7, 0.66, 0.6, 0);
        ps.minSize = 0.08; ps.maxSize = 0.22;
        ps.minLifeTime = 0.3; ps.maxLifeTime = 0.6;
        ps.minEmitPower = 0.35; ps.maxEmitPower = 0.9;
        ps.gravity = new B.Vector3(0, -0.6, 0);
        ps.manualEmitCount = 26;
        ps.blendMode = B.ParticleSystem.BLENDMODE_STANDARD;
        ps.start();
        setTimeout(() => { if (!this.disposed) ps.dispose(false); }, 1200);
    },

    /** Squash on landing, then spring back. */
    squash(e) {
        const node = e.node;
        const base = node.scaling.clone();
        this.tweens.add({
            owner: 'piece',
            duration: 260,
            easing: ease.linear,
            update: t => {
                // Quick squash over the first 30%, then a damped spring back through the rest.
                let k;
                if (t < 0.3) k = Math.sin((t / 0.3) * Math.PI / 2);
                else { const u = (t - 0.3) / 0.7; k = (1 - u) * Math.cos(u * Math.PI * 1.5); }
                node.scaling.set(base.x * (1 + 0.06 * k), base.y * (1 - 0.12 * k), base.z * (1 + 0.06 * k));
            },
            done: () => node.scaling.copyFrom(base),
        });
    },

    animateDrop(e, i, delay, quiet) {
        const B = this.B;
        const end = this.cellPos(i);
        const vertical = this.board.vertical;
        const start = vertical
            ? new B.Vector3(end.x, this.board.dropHeight, end.z)
            : end.add(new B.Vector3(0, 1.4, 0));
        const dist = B.Vector3.Distance(start, end);
        const node = e.node;
        node.position.copyFrom(start);
        if (delay > 0) node.setEnabled(false);
        e.animating = true;
        this.tweens.add({
            owner: 'piece',
            delay,
            duration: vertical ? this.pace + dist * 55 : this.pace * 1.1,
            easing: vertical ? ease.outBounce : ease.outCubic,
            update: t => {
                if (!node.isEnabled()) node.setEnabled(true);
                B.Vector3.LerpToRef(start, end, t, node.position);
            },
            done: () => {
                e.animating = false;
                node.setEnabled(true);
                if (!quiet) {
                    this.landingEffect(e, end);
                    this.sfx(this.landingSound(e));
                    if (!vertical && this.state.game !== 'Battleship') { this.dust(end); this.squash(e); }
                }
            },
        });
    },

    animateMove(e, from, to, n) {
        const B = this.B;
        this.tweens.cancelOwner(e);
        const a = this.cellPos(from);
        const b = this.cellPos(to);
        const dist = B.Vector3.Distance(a, b);
        // Pieces are picked up, carried in an arc (higher for long moves and knights' jumps), and set down.
        const lift = 0.22;
        const arc = e.piece === 'Knight' ? 0.9 : Math.min(0.75, 0.15 + dist * 0.1);
        const node = e.node;
        const dir = b.subtract(a);
        const tiltAxis = dist > 0.01 ? new B.Vector3(dir.z, 0, -dir.x).normalize() : null;
        node.metadata = { cell: to };
        e.animating = true;
        this.pieces.set(to, e);
        const duration = this.pace * (1.05 + Math.min(dist, 6) * 0.12);
        this.tweens.add({
            owner: 'piece',
            duration,
            easing: ease.linear,
            update: t => {
                // 0–18%: lift; 18–85%: travel; 85–100%: set down.
                const up = t < 0.18 ? ease.outCubic(t / 0.18) : t > 0.85 ? 1 - ease.inCubic((t - 0.85) / 0.15) : 1;
                const travel = t <= 0.18 ? 0 : t >= 0.85 ? 1 : ease.inOutCubic((t - 0.18) / 0.67);
                B.Vector3.LerpToRef(a, b, travel, node.position);
                node.position.y += lift * up + Math.sin(Math.PI * travel) * arc;
                if (tiltAxis) {
                    // Lean into the move, straightening as it lands.
                    const lean = Math.sin(Math.PI * travel) * 0.16;
                    node.rotationQuaternion = B.Quaternion.RotationAxis(tiltAxis, lean);
                }
            },
            done: () => {
                e.animating = false;
                node.position.copyFrom(b);
                node.rotationQuaternion = null;
                this.sfx('land');
                if (e.piece !== n.piece || e.variant !== n.variant) {
                    // Promotion (e.g. draughts king, chess queen): swap the model and pop it.
                    this.sfx('promote', 60);
                    node.dispose(false, false);
                    this.pieces.delete(to);
                    const promoted = this.spawn(to, n);
                    if (promoted) this.animatePop(promoted);
                } else {
                    Object.assign(e, n, { node });
                    this.dust(b);
                    this.squash(e);
                }
            },
        });
    },

    animateCapture(e, i, quiet) {
        const B = this.B;
        const node = e.node;
        node.isPickable = false;
        node.getChildMeshes().forEach(m => { m.isPickable = false; });
        const startPos = node.position.clone();
        const slot = this.trays ? this.claimTraySlot(e) : null;
        if (slot) {
            // Knocked off the board in a high arc into the capturer's tray.
            if (!quiet) {
                this.burst(startPos.add(new B.Vector3(0, 0.3, 0)), '#ffffff', '#9ca3af', 14, 1.2);
                this.sfx('capture');
            }
            const end = slot.node.position.clone();
            const baseScale = node.scaling.clone();
            const endScale = slot.node.scaling.clone();
            const height = 1.6 + B.Vector3.Distance(startPos, end) * 0.12;
            const spin = (Math.random() < 0.5 ? -1 : 1) * Math.PI * 2;
            this.tweens.add({
                owner: 'piece',
                duration: this.pace * (quiet ? 0.8 : 2),
                easing: ease.linear,
                update: t => {
                    const u = ease.inOutCubic(t);
                    B.Vector3.LerpToRef(startPos, end, u, node.position);
                    node.position.y += Math.sin(Math.PI * u) * height;
                    B.Vector3.LerpToRef(baseScale, endScale, u, node.scaling);
                    node.rotation.y = spin * u;
                },
                done: () => {
                    node.dispose(false, false);
                    slot.node.setEnabled(true);
                    if (!quiet) this.dust(end);
                },
            });
            return;
        }
        const baseScale = node.scaling.clone();
        if (!quiet) {
            this.burst(startPos.add(new B.Vector3(0, 0.3, 0)), '#ffffff', '#9ca3af', 18, 1.4);
            this.sfx('capture');
        }
        this.tweens.add({
            owner: 'piece',
            duration: this.pace * (quiet ? 0.6 : 1),
            easing: ease.inCubic,
            update: t => {
                node.scaling.copyFrom(baseScale.scale(1 - t * 0.9));
                node.position.y = startPos.y - t * 0.25;
                node.getChildMeshes().forEach(m => { m.visibility = 1 - t; });
            },
            done: () => node.dispose(false, false),
        });
    },

    animateFlip(e) {
        const pivot = e.node.getChildTransformNodes(false).find(n => n.name.endsWith('pivot'));
        if (!pivot) return;
        const baseY = pivot.position.y;
        this.sfx('flip');
        e.animating = true;
        this.tweens.add({
            owner: 'piece',
            duration: this.pace * 1.3,
            easing: ease.inOutCubic,
            update: t => {
                pivot.rotation.z = Math.PI * (1 - t);
                pivot.position.y = baseY + Math.sin(Math.PI * t) * 0.35;
            },
            done: () => {
                e.animating = false;
                pivot.rotation.z = 0;
                pivot.position.y = baseY;
            },
        });
    },

    animatePop(e) {
        const node = e.node;
        const base = node.scaling.clone();
        e.animating = true;
        this.tweens.add({
            owner: 'piece',
            duration: this.pace * 1.2,
            easing: ease.outBack,
            update: t => node.scaling.copyFrom(base.scale(Math.max(0.01, t))),
            done: () => { e.animating = false; node.scaling.copyFrom(base); },
        });
        this.burst(node.position.add(new this.B.Vector3(0, 0.4, 0)), '#fde047', '#f59e0b', 30, 2);
    },

    landingEffect(e, pos) {
        if (this.state.game !== 'Battleship') return;
        if (e.piece === 'Hit') this.burst(pos.add(new this.B.Vector3(0, 0.3, 0)), '#ffb74d', '#e53935', 50, 3);
        else if (e.piece === 'Miss') this.burst(pos.add(new this.B.Vector3(0, 0.1, 0)), '#e0f2fe', '#38bdf8', 36, 2.2);
    },

    // ── Particles ───────────────────────────────────────────────────

    burst(pos, hexA, hexB, count, power) {
        if (!this.gfx.effects) return;
        const B = this.B;
        const ps = new B.ParticleSystem('burst', count, this.scene);
        ps.particleTexture = this.flare;
        ps.emitter = pos.clone();
        ps.createSphereEmitter(0.15);
        ps.color1 = B.Color4.FromHexString(normaliseHex(hexA) + 'ff');
        ps.color2 = B.Color4.FromHexString(normaliseHex(hexB) + 'ff');
        ps.colorDead = new B.Color4(0, 0, 0, 0);
        ps.minSize = 0.04; ps.maxSize = 0.14;
        ps.minLifeTime = 0.25; ps.maxLifeTime = 0.7;
        ps.minEmitPower = power * 0.4; ps.maxEmitPower = power;
        ps.gravity = new B.Vector3(0, -5, 0);
        ps.manualEmitCount = count;
        ps.blendMode = B.ParticleSystem.BLENDMODE_ADD;
        ps.start();
        setTimeout(() => { if (!this.disposed) ps.dispose(false); }, 1500);
    },

    refreshEffects(state) {
        if (state.game !== 'Battleship' || !this.gfx?.effects) { this.clearEffects(); return; }
        const B = this.B;
        for (const [i, ps] of this.effects) {
            if (state.pieces[i] !== 'Hit') { ps.dispose(false); this.effects.delete(i); }
        }
        state.pieces.forEach((p, i) => {
            if (p !== 'Hit' || this.effects.has(i) || !this.board.cells.has(i)) return;
            const ps = new B.ParticleSystem('fire', 40, this.scene);
            ps.particleTexture = this.flare;
            ps.emitter = this.cellPos(i).add(new B.Vector3(0, 0.38, 0));
            ps.createConeEmitter(0.08, Math.PI / 8);
            ps.color1 = new B.Color4(1, 0.75, 0.3, 1);
            ps.color2 = new B.Color4(1, 0.3, 0.1, 1);
            ps.colorDead = new B.Color4(0.2, 0.2, 0.2, 0);
            ps.minSize = 0.05; ps.maxSize = 0.16;
            ps.minLifeTime = 0.2; ps.maxLifeTime = 0.5;
            ps.emitRate = 30;
            ps.minEmitPower = 0.3; ps.maxEmitPower = 0.8;
            ps.gravity = new B.Vector3(0, 1.2, 0);
            ps.blendMode = B.ParticleSystem.BLENDMODE_ADD;
            ps.start();
            this.effects.set(i, ps);
        });
    },

    clearEffects() {
        for (const ps of this.effects.values()) ps.dispose(false);
        this.effects.clear();
    },
};
