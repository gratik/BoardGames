// Minimal per-frame tween runner driven by the scene's render loop.

export const ease = {
    linear: t => t,
    outCubic: t => 1 - Math.pow(1 - t, 3),
    inOutCubic: t => (t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2),
    inCubic: t => t * t * t,
    outBack: t => {
        const c1 = 1.70158, c3 = c1 + 1;
        return 1 + c3 * Math.pow(t - 1, 3) + c1 * Math.pow(t - 1, 2);
    },
    outBounce: t => {
        const n1 = 7.5625, d1 = 2.75;
        if (t < 1 / d1) return n1 * t * t;
        if (t < 2 / d1) return n1 * (t -= 1.5 / d1) * t + 0.75;
        if (t < 2.5 / d1) return n1 * (t -= 2.25 / d1) * t + 0.9375;
        return n1 * (t -= 2.625 / d1) * t + 0.984375;
    },
};

export class Tweens {
    constructor() {
        this.active = new Set();
    }

    /**
     * @param {object} o
     * @param {number} o.duration  milliseconds
     * @param {number} [o.delay]   milliseconds
     * @param {(t:number)=>void} o.update  receives eased progress 0..1
     * @param {(t:number)=>number} [o.easing]
     * @param {()=>void} [o.done]
     * @param {object} [o.owner]   tweens sharing an owner can be cancelled together
     */
    add(o) {
        const tween = { elapsed: -(o.delay ?? 0), easing: ease.linear, ...o };
        this.active.add(tween);
        return tween;
    }

    cancelOwner(owner, finish = false) {
        for (const t of this.active) {
            if (t.owner === owner) {
                this.active.delete(t);
                if (finish) { t.update(t.easing(1)); t.done?.(); }
            }
        }
    }

    /** Jumps every running tween to its end state. */
    finishAll() {
        for (const t of [...this.active]) {
            this.active.delete(t);
            t.update(t.easing(1));
            t.done?.();
        }
    }

    tick(dtMs) {
        for (const t of this.active) {
            t.elapsed += dtMs * (this.speed ?? 1); // speed > 1 under reduced motion
            if (t.elapsed < 0) continue;
            const p = Math.min(1, t.elapsed / t.duration);
            t.update(t.easing(p));
            if (p >= 1) {
                this.active.delete(t);
                t.done?.();
            }
        }
    }

    get busy() { return this.active.size > 0; }
}
