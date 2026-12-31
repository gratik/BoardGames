import { WIDTH, HEIGHT, VectorGame, wrap, dist, drawRing, drawHud, isBlinking } from '../arcade.js';

export class GravityWell extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.es = [];
        this.spawnDuel();
    }

    spawnDuel() {
        this.x = 74; this.y = HEIGHT - 96; this.vx = 0; this.vy = -18; this.angle = -Math.PI / 2;
        this.rival = { x: WIDTH - 74, y: 102, vx: 0, vy: 18, angle: Math.PI / 2, cd: 950 };
        this.bullets = []; this.es = [];
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 210;
        this.bullets.push({ x: this.x, y: this.y, vx: this.vx + Math.cos(this.angle) * 260, vy: this.vy + Math.sin(this.angle) * 260, life: 1300 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3200;
        this.x = 40 + this.rng() * (WIDTH - 80);
        this.y = 70 + this.rng() * (HEIGHT - 140);
        this.vx = 0; this.vy = 0;
        this.sounds.push('drop');
    }

    pullGravity(entity, dt) {
        const dx = WIDTH / 2 - entity.x, dy = HEIGHT / 2 - entity.y;
        const d = Math.max(38, Math.hypot(dx, dy));
        const g = (this.mode === 'b' ? 5200 : 3800) / (d * d);
        entity.vx += (dx / d) * g * dt * 18;
        entity.vy += (dy / d) * g * dt * 18;
        entity.vx *= Math.pow(0.95, dt); entity.vy *= Math.pow(0.95, dt);
        entity.x = wrap(entity.x + entity.vx * dt, WIDTH);
        entity.y = wrap(entity.y + entity.vy * dt, HEIGHT);
        return d;
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        if (this.stickX) this.angle += this.stickX * 3.8 * dt;
        if (this.thrustHeld || this.stickY < -0.2) {
            this.vx += Math.cos(this.angle) * 145 * dt;
            this.vy += Math.sin(this.angle) * 145 * dt;
        }
        if (this.fireHeld) this.fire();

        const starDist = this.pullGravity(this, dt);
        if (starDist < 24 && this.invulnerable <= 0) { this.loseLife(() => this.spawnDuel()); return; }

        const r = this.rival;
        const aim = Math.atan2(this.y - r.y, this.x - r.x);
        r.angle += Math.sign(((aim - r.angle + Math.PI * 3) % (Math.PI * 2)) - Math.PI) * 2.2 * dt;
        r.vx += Math.cos(r.angle) * (64 + this.field * 6) * dt;
        r.vy += Math.sin(r.angle) * (64 + this.field * 6) * dt;
        const rStar = this.pullGravity(r, dt);
        r.cd -= ms;
        if (r.cd <= 0) {
            r.cd = Math.max(750, 1500 - this.field * 80);
            this.es.push({ x: r.x, y: r.y, vx: Math.cos(aim) * 170, vy: Math.sin(aim) * 170, life: 1600 });
        }

        this.bullets = this.bullets.filter((b) => {
            b.x = wrap(b.x + b.vx * dt, WIDTH); b.y = wrap(b.y + b.vy * dt, HEIGHT); b.life -= ms;
            return b.life > 0 && dist(b.x, b.y, WIDTH / 2, HEIGHT / 2) > 20;
        });
        this.es = this.es.filter((b) => {
            b.x = wrap(b.x + b.vx * dt, WIDTH); b.y = wrap(b.y + b.vy * dt, HEIGHT); b.life -= ms;
            if (dist(b.x, b.y, this.x, this.y) < 12 && this.invulnerable <= 0) { this.loseLife(() => this.spawnDuel()); return false; }
            return b.life > 0 && dist(b.x, b.y, WIDTH / 2, HEIGHT / 2) > 20;
        });

        const hit = this.bullets.find((b) => dist(b.x, b.y, r.x, r.y) < 16);
        if (hit || rStar < 22) {
            this.explode(r.x, r.y);
            this.field++;
            this.point(hit ? 300 : 180, 'fanfare');
            this.spawnDuel();
            return;
        }
        if (dist(this.x, this.y, r.x, r.y) < 18 && this.invulnerable <= 0) {
            this.loseLife(() => this.spawnDuel());
        }
    }

    advise() {
        const diff = ((Math.atan2(this.rival.y - this.y, this.rival.x - this.x) - this.angle + Math.PI * 3) % (Math.PI * 2)) - Math.PI;
        return { x: Math.sign(diff), thrust: dist(this.x, this.y, WIDTH / 2, HEIGHT / 2) < 95, fire: Math.abs(diff) < 0.28, warp: this.es.length >= 2 && this.specialCd <= 0 };
    }

    draw(v, state) {
        drawRing(v, WIDTH / 2, HEIGHT / 2, 18, 10, this.elapsed / 220, 1.2);
        v.stroke([[WIDTH / 2 - 26, HEIGHT / 2], [WIDTH / 2 + 26, HEIGHT / 2]], false, 0.7);
        v.stroke([[WIDTH / 2, HEIGHT / 2 - 26], [WIDTH / 2, HEIGHT / 2 + 26]], false, 0.7);
        v.at(this.rival.x, this.rival.y, this.rival.angle, () =>
            v.stroke([[11, 0], [-8, -6], [-4, 0], [-8, 6]], true, 1.1));
        for (const b of this.bullets) v.stroke([[b.x - 3, b.y], [b.x + 3, b.y]], false, 1);
        for (const b of this.es) drawRing(v, b.x, b.y, 2.5, 4, 0, 0.9);
        if (!isBlinking(this)) {
            v.at(this.x, this.y, this.angle, () =>
                v.stroke([[12, 0], [-7, -7], [-3, 0], [-7, 7]], true, 1.15));
        }
        this.drawBursts(v);
        drawHud(v, this, state, `RD ${this.field}`, 'OUTFLOWN');
    }
}

export default {
    id: 'gravity-well', name: 'Gravity Well',
    tagline: 'Orbit the central star and outshoot a rival fighter across shifting gravity.',
    like: { name: 'Space Wars', year: 1982 },
    overlay: 'rgba(110, 190, 255, 0.14)',
    buttons: ['Start', 'Warp', 'Thrust', 'Fire'],
    prompt: 'Hold your orbit.',
    games: { a: 'Orbit', b: 'Binary' },
    how: ['Turn with the stick and hold Button 3 or Up to thrust.', 'Button 4 fires bolts around the gravity well.', 'Button 2 warps clear of incoming fire.'],
    scores: 'Rival KO 300. Gravity crash 180. Extra ship at 10,000.',
    create: (o) => new GravityWell(o),
};
