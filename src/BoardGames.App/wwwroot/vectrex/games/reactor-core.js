import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class ReactorCore extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = [];
        this.newRoom();
    }

    newRoom() {
        this.x = WIDTH / 2; this.y = HEIGHT - 64; this.angle = -Math.PI / 2;
        this.armed = false; this.fuse = 0;
        this.guards = Array.from({ length: 2 + Math.min(3, this.field) }, (_, i) => ({
            x: 68 + i * 70, y: 120 + (i % 2) * 56, a: i * 1.4,
        }));
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 190;
        this.bullets.push({ x: this.x, y: this.y, vx: Math.cos(this.angle) * 260, vy: Math.sin(this.angle) * 260, life: 950 });
        this.sounds.push('shot');
    }

    special() {
        if (!this.armed && dist(this.x, this.y, WIDTH / 2, HEIGHT / 2) < 42) {
            this.armed = true; this.fuse = 6000;
            this.point(250, 'stage');
        }
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        if (this.stickX) this.angle += this.stickX * 3.3 * dt;
        const drive = this.thrustHeld ? 1 : Math.max(0, -this.stickY);
        if (drive > 0) {
            this.x = clamp(this.x + Math.cos(this.angle) * 120 * dt, 24, WIDTH - 24);
            this.y = clamp(this.y + Math.sin(this.angle) * 120 * dt, 52, HEIGHT - 44);
        }
        if (this.fireHeld) this.fire();

        this.bullets = this.bullets.filter((b) => {
            b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms;
            return b.life > 0 && b.x > 16 && b.x < WIDTH - 16 && b.y > 46 && b.y < HEIGHT - 38;
        });

        for (const g of [...this.guards]) {
            g.a += 1.4 * dt;
            g.x = clamp(g.x + Math.cos(g.a) * (42 + this.field * 6) * dt, 34, WIDTH - 34);
            g.y = clamp(g.y + Math.sin(g.a) * (34 + this.field * 5) * dt, 62, HEIGHT - 60);
            const hit = this.bullets.find((b) => dist(b.x, b.y, g.x, g.y) < 15);
            if (hit) {
                this.bullets = this.bullets.filter((b) => b !== hit);
                this.guards = this.guards.filter((o) => o !== g);
                this.explode(g.x, g.y);
                this.point(180);
                continue;
            }
            if (dist(g.x, g.y, this.x, this.y) < 16 && this.invulnerable <= 0) this.loseLife(() => this.newRoom());
        }

        if (!this.armed && dist(this.x, this.y, WIDTH / 2, HEIGHT / 2) < 30 && this.guards.length === 0) {
            this.armed = true; this.fuse = 6000; this.point(250, 'stage');
        }
        if (this.armed) {
            this.fuse -= ms;
            if (this.y > HEIGHT - 56) { this.field++; this.point(600, 'fanfare'); this.newRoom(); return; }
            if (this.fuse <= 0) this.loseLife(() => this.newRoom());
        }
    }

    advise() {
        const target = this.guards[0] ?? (this.armed ? { x: WIDTH / 2, y: HEIGHT - 48 } : { x: WIDTH / 2, y: HEIGHT / 2 });
        const diff = ((Math.atan2(target.y - this.y, target.x - this.x) - this.angle + Math.PI * 3) % (Math.PI * 2)) - Math.PI;
        return { x: Math.sign(diff), thrust: Math.abs(diff) < 0.7, fire: Boolean(this.guards.length) && Math.abs(diff) < 0.25, warp: !this.armed && dist(this.x, this.y, WIDTH / 2, HEIGHT / 2) < 40 };
    }

    draw(v, state) {
        drawBox(v, WIDTH / 2, HEIGHT / 2 + 4, WIDTH - 32, HEIGHT - 84, 1.1);
        drawRing(v, WIDTH / 2, HEIGHT / 2, this.armed ? 26 : 22, 8, this.elapsed / (this.armed ? 90 : 320), 1.2);
        if (this.armed) v.text(`OUT ${Math.ceil(this.fuse / 1000)}`, WIDTH / 2, HEIGHT / 2 + 4, 10, 'center');
        for (const g of this.guards) drawBox(v, g.x, g.y, 16, 16, 1);
        for (const b of this.bullets) v.stroke([[b.x - 3, b.y], [b.x + 3, b.y]], false, 1);
        if (!isBlinking(this)) {
            v.at(this.x, this.y, this.angle, () => v.stroke([[10, 0], [-8, -6], [-4, 0], [-8, 6]], true, 1.15));
        }
        this.drawBursts(v);
        drawHud(v, this, state, this.armed ? 'ESCAPE' : `CORE ${this.field}`);
    }
}

export default {
    id: 'reactor-core', name: 'Reactor Core',
    tagline: 'Fight into the core chamber, arm the charge, and escape before detonation.',
    like: { name: 'Cosmic Chasm', year: 1982 },
    overlay: 'rgba(255, 126, 103, 0.14)',
    buttons: ['Start', 'Arm', 'Thrust', 'Fire'],
    prompt: 'Arm the core.',
    games: { a: 'Breach', b: 'Overload' },
    how: ['Turn with the stick and thrust with Button 3 or Up.', 'Button 4 destroys chamber guards.', 'Fly into the core (or press Button 2) to arm it, then reach the bottom exit before time expires.'],
    scores: 'Guard 180. Core armed 250. Escape 600. Extra life at 10,000.',
    create: (o) => new ReactorCore(o),
};
