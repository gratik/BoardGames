export const WIDTH = 360;
export const HEIGHT = 480;
export const TAU = Math.PI * 2;

export const clamp = (n, lo, hi) => Math.max(lo, Math.min(hi, n));
export const wrap = (n, edge) => ((n % edge) + edge) % edge;
export const dist = (ax, ay, bx, by) => Math.hypot(ax - bx, ay - by);

export function drawBox(v, x, y, w, h, size = 1) {
    v.stroke([[x - w / 2, y - h / 2], [x + w / 2, y - h / 2], [x + w / 2, y + h / 2], [x - w / 2, y + h / 2]], true, size);
}

export function drawRing(v, x, y, r, sides = 10, angle = 0, size = 1) {
    const pts = Array.from({ length: sides }, (_, i) => {
        const a = angle + (i * TAU) / sides;
        return [x + Math.cos(a) * r, y + Math.sin(a) * r];
    });
    v.stroke(pts, true, size);
}

export function drawBurst(v, x, y, progress, radius = 16) {
    const r = 3 + progress * radius;
    const pts = Array.from({ length: 12 }, (_, i) => {
        const a = (i * TAU) / 12;
        const k = i % 2 ? 0.5 : 1;
        return [x + Math.cos(a) * r * k, y + Math.sin(a) * r * k];
    });
    v.stroke(pts, false, 0.9);
}

export function drawHud(v, game, state, rightLabel = null, overText = 'GAME OVER') {
    v.text(String(game.score).padStart(6, '0'), 28, 30, 11);
    const label = rightLabel ?? `LV ${game.field}`;
    v.text(label, WIDTH - 28, 30, 10, 'right');
    for (let i = 0; i < Math.max(0, Math.min(6, game.lives)); i++) {
        v.at(30 + i * 14, HEIGHT - 26, -Math.PI / 2, () =>
            v.stroke([[6, 0], [-4, -4], [-2, 0], [-4, 4], [6, 0]], false, 0.8));
    }
    if (game.specialCd > 0) {
        v.text(`B2 ${Math.ceil(game.specialCd / 1000)}`, WIDTH - 28, HEIGHT - 22, 9, 'right');
    }
    if (game.over) {
        v.text(overText, WIDTH / 2, HEIGHT / 2 - 12, 18, 'center');
        v.text('PRESS 1 TO RETURN', WIDTH / 2, HEIGHT / 2 + 16, 10, 'center');
    } else if (state === 'paused') {
        v.text('PAUSED', WIDTH / 2, HEIGHT / 2, 18, 'center');
    }
}

/** Returns true when a newly spawned player should blink off (never on frame 1 previews). */
export const isBlinking = (game) =>
    game.invulnerable > 0 && game.elapsed > 150 && Math.floor(game.invulnerable / 100) % 2 === 1;

/** Shared base for original vector-console games: browser-free rules, sounds, lives, and demo AI hooks. */
export class VectorGame {
    constructor({ mode = 'a', rng = Math.random, lives = 3, bonusAt = 10000 } = {}) {
        this.mode = mode;
        this.rng = rng;
        this.startLives = lives;
        this.bonusAt = bonusAt;
        this.score = 0;
        this.lives = lives;
        this.field = 1;
        this.over = false;
        this.bonus = false;
        this.sounds = [];
        this.stickX = 0;
        this.stickY = 0;
        this.thrustHeld = false;
        this.fireHeld = false;
        this.reload = 0;
        this.specialCd = 0;
        this.invulnerable = 1200;
        this.elapsed = 0;
        this.bursts = [];
        this.shake = 0;
        this.shakeTimer = 0;
        this.hitStop = 0;
        this.x = WIDTH / 2;
        this.y = HEIGHT / 2;
        this.angle = -Math.PI / 2;
    }

    point(n, sound = 'point') {
        const before = this.score;
        this.score += n;
        this.sounds.push(sound);
        if (!this.bonus && before < this.bonusAt && this.score >= this.bonusAt) {
            this.bonus = true;
            this.lives++;
            this.sounds.push('forgiven');
        }
    }

    triggerShake(amount = 4, ms = 160) {
        if (amount >= this.shake || this.shakeTimer <= 0) this.shake = amount;
        this.shakeTimer = Math.max(this.shakeTimer, ms);
    }

    explode(x, y) {
        this.bursts.push({ x, y, life: 260, max: 260 });
        this.triggerShake(3.2, 140);
        this.sounds.push('rattle');
    }

    loseLife(onRespawn) {
        this.explode(this.x, this.y);
        this.triggerShake(6.5, 260);
        this.hitStop = Math.max(this.hitStop, 55);
        this.lives--;
        this.sounds.push('miss');
        if (this.lives <= 0) {
            this.over = true;
            this.sounds.push('over');
            return;
        }
        this.invulnerable = 1400;
        onRespawn?.();
    }

    lean(x, y = 0) {
        this.stickX = clamp(x || 0, -1, 1);
        this.stickY = clamp(y || 0, -1, 1);
    }

    hold(button, down) {
        if (button === 'thrust') this.thrustHeld = Boolean(down);
        if (button === 'fire') this.fireHeld = Boolean(down);
    }

    press(button) {
        if (button === 'one' && this.over) { this.restart(); return; }
        if (this.over) return;
        if (button === 'fire') this.fire?.();
        if (button === 'thrust') this.thrustHeld = true;
        if (button === 'warp') this.special?.();
    }

    tickTimers(ms) {
        this.elapsed += ms;
        this.reload = Math.max(0, this.reload - ms);
        this.specialCd = Math.max(0, this.specialCd - ms);
        this.invulnerable = Math.max(0, this.invulnerable - ms);
        this.shakeTimer = Math.max(0, this.shakeTimer - ms);
        if (this.shakeTimer <= 0) this.shake = 0;
        this.bursts = this.bursts.map((b) => ({ ...b, life: b.life - ms })).filter((b) => b.life > 0);
    }

    drawBursts(v) {
        for (const b of this.bursts) drawBurst(v, b.x, b.y, 1 - b.life / b.max);
    }

    /** Factory helper for clean metadata + consistent create(). */
    static define(spec) { return spec; }
}
