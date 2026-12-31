import { WIDTH, HEIGHT, TAU, VectorGame, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class PrismCore extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.foes = [];
        this.angle = -Math.PI / 2; this.spawnCd = 550;
        this.x = WIDTH / 2; this.y = HEIGHT / 2;
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 6) return;
        this.reload = 140;
        this.bullets.push({
            x: WIDTH / 2 + Math.cos(this.angle) * 28,
            y: HEIGHT / 2 + Math.sin(this.angle) * 28,
            vx: Math.cos(this.angle) * 280,
            vy: Math.sin(this.angle) * 280,
            life: 900,
        });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3600;
        for (const f of this.foes) this.explode(WIDTH / 2 + Math.cos(f.a) * f.r, HEIGHT / 2 + Math.sin(f.a) * f.r);
        this.point(this.foes.length * 50, 'stage');
        this.foes = [];
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        if (Math.hypot(this.stickX, this.stickY) > 0.15) this.angle = Math.atan2(this.stickY, this.stickX);
        if (this.fireHeld) this.fire();

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.foes.length < 7 + this.field) {
            this.spawnCd = Math.max(360, 920 - this.field * 65);
            this.foes.push({ a: this.rng() * TAU, r: 176, sp: (this.mode === 'b' ? 52 : 38) + this.field * 4 });
        }
        this.bullets = this.bullets.filter((b) => { b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms; return b.life > 0; });

        for (const f of [...this.foes]) {
            f.r -= f.sp * dt;
            const fx = WIDTH / 2 + Math.cos(f.a) * f.r, fy = HEIGHT / 2 + Math.sin(f.a) * f.r;
            const hit = this.bullets.find((b) => dist(b.x, b.y, fx, fy) < 14);
            if (hit) {
                this.bullets = this.bullets.filter((b) => b !== hit);
                this.foes = this.foes.filter((o) => o !== f);
                this.explode(fx, fy);
                this.point(110);
                this.field = 1 + Math.floor(this.score / 1200);
                continue;
            }
            if (f.r < 30) {
                this.foes = this.foes.filter((o) => o !== f);
                if (this.invulnerable <= 0) { this.loseLife(() => { this.foes = []; }); return; }
            }
        }
    }

    advise() {
        const t = [...this.foes].sort((a, b) => a.r - b.r)[0];
        if (!t) return { x: 0, y: 0, fire: false };
        return { x: Math.cos(t.a), y: Math.sin(t.a), fire: true, warp: this.foes.some((f) => f.r < 54) && this.specialCd <= 0 };
    }

    draw(v, state) {
        drawRing(v, WIDTH / 2, HEIGHT / 2, 165, 16, 0, 0.65);
        drawRing(v, WIDTH / 2, HEIGHT / 2, 28, 8, this.elapsed / 260, 1.2);
        for (const f of this.foes) {
            const fx = WIDTH / 2 + Math.cos(f.a) * f.r, fy = HEIGHT / 2 + Math.sin(f.a) * f.r;
            drawRing(v, fx, fy, 9, 4, f.a, 1.05);
        }
        for (const b of this.bullets) v.stroke([[b.x - 2, b.y], [b.x + 2, b.y]], false, 1);
        if (!isBlinking(this)) {
            const px = WIDTH / 2 + Math.cos(this.angle) * 32, py = HEIGHT / 2 + Math.sin(this.angle) * 32;
            v.at(px, py, this.angle, () => v.stroke([[12, 0], [-6, -7], [-3, 0], [-6, 7]], true, 1.2));
        }
        this.drawBursts(v);
        drawHud(v, this, state, `WV ${this.field}`, 'BREACHED');
    }
}

export default {
    id: 'prism-core', name: 'Prism Core',
    tagline: 'Defend the central prism against geometric waves converging from every angle.',
    like: { name: 'Bedlam', year: 1983 },
    overlay: 'rgba(255, 118, 224, 0.14)',
    buttons: ['Start', 'Burst', 'Hold', 'Fire'],
    prompt: 'Guard the core.',
    games: { a: 'Pulse', b: 'Chaos' },
    how: ['Point the stick in any direction to rotate around the prism.', 'Button 4 fires outward at closing shapes.', 'Button 2 clears every shape with a shockwave burst.'],
    scores: 'Shape 110. Burst clear 50 each. Extra life at 10,000.',
    create: (o) => new PrismCore(o),
};
