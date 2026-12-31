import { WIDTH, HEIGHT, VectorGame, wrap, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class SunDrift extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = [];
        this.x = WIDTH / 2; this.y = 115; this.vx = 38; this.vy = 0; this.angle = 0;
        this.spawnWave();
    }

    spawnWave() {
        this.pods = Array.from({ length: 3 }, (_, i) => ({
            x: WIDTH / 2 + Math.cos(i * 2.1) * 110,
            y: HEIGHT / 2 + Math.sin(i * 2.1) * 130,
        }));
        this.foes = Array.from({ length: 2 + Math.min(3, this.field) }, (_, i) => ({
            x: i % 2 ? 32 : WIDTH - 32,
            y: 90 + i * 70,
            vx: i % 2 ? 42 : -42,
            vy: 22,
        }));
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 180;
        this.bullets.push({ x: this.x, y: this.y, vx: this.vx + Math.cos(this.angle) * 260, vy: this.vy + Math.sin(this.angle) * 260, life: 950 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3800;
        this.foes = this.foes.filter((f) => dist(f.x, f.y, this.x, this.y) > 100);
        this.explode(this.x, this.y);
        this.point(100, 'stage');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        if (this.stickX) this.angle += this.stickX * 3.5 * dt;
        if (this.thrustHeld || this.stickY < -0.2) {
            this.vx += Math.cos(this.angle) * 130 * dt;
            this.vy += Math.sin(this.angle) * 130 * dt;
        }
        // Central star gravity pull.
        const sx = WIDTH / 2 - this.x, sy = HEIGHT / 2 - this.y;
        const sd = Math.max(40, Math.hypot(sx, sy));
        this.vx += (sx / sd) * (3600 / (sd * sd)) * dt * 20;
        this.vy += (sy / sd) * (3600 / (sd * sd)) * dt * 20;
        this.vx *= Math.pow(0.92, dt); this.vy *= Math.pow(0.92, dt);
        this.x = wrap(this.x + this.vx * dt, WIDTH);
        this.y = wrap(this.y + this.vy * dt, HEIGHT);
        if (sd < 28 && this.invulnerable <= 0) { this.loseLife(() => { this.x = WIDTH / 2; this.y = 100; this.vx = 40; this.vy = 0; }); return; }
        if (this.fireHeld) this.fire();

        this.bullets = this.bullets.filter((b) => { b.x = wrap(b.x + b.vx * dt, WIDTH); b.y = wrap(b.y + b.vy * dt, HEIGHT); b.life -= ms; return b.life > 0; });
        const saved = this.pods.filter((p) => dist(p.x, p.y, this.x, this.y) < 20);
        if (saved.length) { this.pods = this.pods.filter((p) => !saved.includes(p)); this.point(saved.length * 300, 'home'); }

        for (const f of [...this.foes]) {
            f.x = wrap(f.x + f.vx * dt, WIDTH); f.y = wrap(f.y + f.vy * dt, HEIGHT);
            const hit = this.bullets.find((b) => dist(b.x, b.y, f.x, f.y) < 15);
            if (hit) { this.bullets = this.bullets.filter((b) => b !== hit); this.foes = this.foes.filter((o) => o !== f); this.explode(f.x, f.y); this.point(160); continue; }
            if (dist(f.x, f.y, this.x, this.y) < 16 && this.invulnerable <= 0) this.loseLife(() => { this.x = WIDTH / 2; this.y = 100; this.vx = 40; this.vy = 0; });
        }
        if (this.pods.length === 0 && this.foes.length === 0) { this.field++; this.point(400, 'fanfare'); this.spawnWave(); }
    }

    advise() {
        const t = this.foes[0] ?? this.pods[0];
        if (!t) return { x: 0, thrust: false, fire: false };
        const diff = ((Math.atan2(t.y - this.y, t.x - this.x) - this.angle + Math.PI * 3) % (Math.PI * 2)) - Math.PI;
        return { x: Math.sign(diff), thrust: Math.abs(diff) < 0.7 && dist(this.x, this.y, WIDTH / 2, HEIGHT / 2) < 90, fire: Boolean(this.foes.length) && Math.abs(diff) < 0.25 };
    }

    draw(v, state) {
        drawRing(v, WIDTH / 2, HEIGHT / 2, 22, 12, this.elapsed / 300, 1.3);
        drawRing(v, WIDTH / 2, HEIGHT / 2, 12, 6, -this.elapsed / 180, 0.9);
        for (const p of this.pods) drawRing(v, p.x, p.y, 7, 4, this.elapsed / 180, 1);
        for (const f of this.foes) v.stroke([[f.x - 10, f.y - 6], [f.x + 10, f.y], [f.x - 10, f.y + 6]], true, 1);
        for (const b of this.bullets) v.stroke([[b.x - 2, b.y], [b.x + 2, b.y]], false, 1);
        if (!isBlinking(this)) {
            v.at(this.x, this.y, this.angle, () => v.stroke([[10, 0], [-7, -6], [-3, 0], [-7, 6]], true, 1.15));
        }
        this.drawBursts(v);
        drawHud(v, this, state, `POD ${this.pods.length}`);
    }
}

export default {
    id: 'sun-drift', name: 'Sun Drift',
    tagline: 'Orbit a glowing star, rescue stranded pods, and clear hostile fighters.',
    like: { name: 'Solar Quest', year: 1982 },
    overlay: 'rgba(255, 216, 89, 0.14)',
    buttons: ['Start', 'Nova', 'Thrust', 'Fire'],
    prompt: 'Clear the orbit.',
    games: { a: 'Orbit', b: 'Flare' },
    how: ['Turn with the stick, thrust with Button 3 or Up, fire with Button 4.', 'Button 2 fires a close-range nova pulse.', 'Stay clear of the central star while rescuing every diamond pod.'],
    scores: 'Fighter 160. Pod rescued 300. Wave cleared 400. Extra life at 10,000.',
    create: (o) => new SunDrift(o),
};
