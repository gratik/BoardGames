import { WIDTH, HEIGHT, TAU, VectorGame, wrap, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class RingSiege extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.mines = [];
        this.newCastle();
    }

    newCastle() {
        this.x = WIDTH / 2; this.y = HEIGHT - 76; this.vx = 0; this.vy = 0; this.angle = -Math.PI / 2;
        this.rings = [0, 1, 2].map((i) => ({ r: 34 + i * 18, spin: 0, dir: i % 2 ? -1 : 1, segs: Array(10).fill(true) }));
        this.bullets = []; this.mines = [];
        this.mineCd = 1600;
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 5) return;
        this.reload = 170;
        this.bullets.push({ x: this.x, y: this.y, vx: this.vx + Math.cos(this.angle) * 260, vy: this.vy + Math.sin(this.angle) * 260, life: 1000 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3200;
        this.x = 38 + this.rng() * (WIDTH - 76);
        this.y = 68 + this.rng() * (HEIGHT - 136);
        this.vx = 0; this.vy = 0;
        this.sounds.push('drop');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        if (this.stickX) this.angle += this.stickX * 3.8 * dt;
        if (this.thrustHeld || this.stickY < -0.2) {
            this.vx += Math.cos(this.angle) * 140 * dt;
            this.vy += Math.sin(this.angle) * 140 * dt;
        }
        this.vx *= Math.pow(0.92, dt); this.vy *= Math.pow(0.92, dt);
        this.x = wrap(this.x + this.vx * dt, WIDTH);
        this.y = wrap(this.y + this.vy * dt, HEIGHT);
        if (this.fireHeld) this.fire();

        for (const ring of this.rings) ring.spin = wrap(ring.spin + ring.dir * (0.45 + this.field * 0.08) * dt, TAU);
        this.mineCd -= ms;
        if (this.mineCd <= 0 && this.mines.length < 3) {
            this.mineCd = Math.max(900, 1900 - this.field * 100);
            this.mines.push({ x: WIDTH / 2, y: HEIGHT / 2 });
        }
        for (const m of [...this.mines]) {
            const a = Math.atan2(this.y - m.y, this.x - m.x);
            m.x += Math.cos(a) * (48 + this.field * 5) * dt;
            m.y += Math.sin(a) * (48 + this.field * 5) * dt;
            if (dist(m.x, m.y, this.x, this.y) < 14 && this.invulnerable <= 0) { this.loseLife(() => this.newCastle()); return; }
        }

        this.bullets = this.bullets.filter((b) => {
            b.x = wrap(b.x + b.vx * dt, WIDTH); b.y = wrap(b.y + b.vy * dt, HEIGHT); b.life -= ms;
            const mHit = this.mines.find((m) => dist(m.x, m.y, b.x, b.y) < 12);
            if (mHit) { this.mines = this.mines.filter((o) => o !== mHit); this.explode(mHit.x, mHit.y); this.point(100); return false; }
            const d = dist(b.x, b.y, WIDTH / 2, HEIGHT / 2);
            if (d < 20) {
                this.explode(WIDTH / 2, HEIGHT / 2);
                this.field++;
                this.point(600, 'fanfare');
                this.newCastle();
                return false;
            }
            for (const ring of this.rings) {
                if (Math.abs(d - ring.r) < 8) {
                    const a = wrap(Math.atan2(b.y - HEIGHT / 2, b.x - WIDTH / 2) - ring.spin, TAU);
                    const idx = Math.floor((a / TAU) * 10) % 10;
                    if (ring.segs[idx]) { ring.segs[idx] = false; this.explode(b.x, b.y); this.point(50); return false; }
                }
            }
            return b.life > 0;
        });
    }

    advise() {
        const diff = ((Math.atan2(HEIGHT / 2 - this.y, WIDTH / 2 - this.x) - this.angle + Math.PI * 3) % TAU) - Math.PI;
        return { x: Math.sign(diff), thrust: false, fire: Math.abs(diff) < 0.25 };
    }

    draw(v, state) {
        drawRing(v, WIDTH / 2, HEIGHT / 2, 16, 6, this.elapsed / 180, 1.2);
        for (const ring of this.rings) {
            for (let i = 0; i < 10; i++) {
                if (!ring.segs[i]) continue;
                const a1 = ring.spin + (i * TAU) / 10, a2 = ring.spin + ((i + 0.9) * TAU) / 10;
                v.stroke([[WIDTH / 2 + Math.cos(a1) * ring.r, HEIGHT / 2 + Math.sin(a1) * ring.r], [WIDTH / 2 + Math.cos(a2) * ring.r, HEIGHT / 2 + Math.sin(a2) * ring.r]], false, 1.15);
            }
        }
        for (const m of this.mines) drawRing(v, m.x, m.y, 6, 4, this.elapsed / 100, 1);
        for (const b of this.bullets) v.stroke([[b.x - 2, b.y], [b.x + 2, b.y]], false, 1);
        if (!isBlinking(this)) {
            v.at(this.x, this.y, this.angle, () => v.stroke([[11, 0], [-7, -7], [-3, 0], [-7, 7]], true, 1.15));
        }
        this.drawBursts(v);
        drawHud(v, this, state, `ST ${this.field}`, 'OVERWHELMED');
    }
}

export default {
    id: 'ring-siege', name: 'Ring Siege',
    tagline: 'Blast gaps through three spinning shield rings and shatter the fortress core.',
    like: { name: 'Star Castle', year: 1983 },
    overlay: 'rgba(255, 108, 128, 0.14)',
    buttons: ['Start', 'Warp', 'Thrust', 'Fire'],
    prompt: 'Crack the rings.',
    games: { a: 'Siege', b: 'Overdrive' },
    how: ['Turn with the stick, thrust with Button 3 or Up, fire with Button 4.', 'Carve gaps in the rotating rings to hit the central cannon.', 'Button 2 warps clear of chasing sparks.'],
    scores: 'Ring segment 50. Spark 100. Core shattered 600. Extra ship at 10,000.',
    create: (o) => new RingSiege(o),
};
