import { WIDTH, HEIGHT, VectorGame, wrap, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class FuelConvoy extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = [];
        this.x = WIDTH / 2; this.y = HEIGHT / 2 + 62; this.angle = -Math.PI / 2;
        this.cells = Array.from({ length: 6 }, (_, i) => ({
            x: WIDTH / 2 + Math.cos((i * Math.PI * 2) / 6) * 28,
            y: HEIGHT / 2 + Math.sin((i * Math.PI * 2) / 6) * 28,
            stolenBy: null,
        }));
        this.spawnWave();
    }

    spawnWave() {
        this.raiders = Array.from({ length: 2 + Math.min(3, this.field) }, (_, i) => ({
            x: i % 2 ? 22 : WIDTH - 22,
            y: 72 + i * 84,
            target: null,
            carrying: null,
        }));
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 180;
        this.bullets.push({ x: this.x, y: this.y, vx: Math.cos(this.angle) * 280, vy: Math.sin(this.angle) * 280, life: 900 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3500;
        for (const r of this.raiders) if (r.carrying) { r.carrying.stolenBy = null; r.carrying = null; }
        this.point(60, 'stage');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        if (this.stickX) this.angle += this.stickX * 3.5 * dt;
        if (this.thrustHeld || this.stickY < -0.2) {
            this.x = wrap(this.x + Math.cos(this.angle) * 130 * dt, WIDTH);
            this.y = wrap(this.y + Math.sin(this.angle) * 130 * dt, HEIGHT);
        }
        if (this.fireHeld) this.fire();

        this.bullets = this.bullets.filter((b) => {
            b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms;
            return b.life > 0 && b.x > 0 && b.x < WIDTH && b.y > 0 && b.y < HEIGHT;
        });

        for (const r of [...this.raiders]) {
            const sp = 36 + this.field * 5;
            if (!r.carrying) {
                const free = this.cells.find((c) => !c.stolenBy);
                const tx = free ? free.x : this.x, ty = free ? free.y : this.y;
                const a = Math.atan2(ty - r.y, tx - r.x);
                r.x += Math.cos(a) * sp * dt; r.y += Math.sin(a) * sp * dt;
                if (free && dist(r.x, r.y, free.x, free.y) < 16) { free.stolenBy = r; r.carrying = free; }
            } else {
                const a = Math.atan2(r.y - HEIGHT / 2, r.x - WIDTH / 2);
                r.x += Math.cos(a) * (sp * 0.72) * dt; r.y += Math.sin(a) * (sp * 0.72) * dt;
                r.carrying.x = r.x; r.carrying.y = r.y;
                if (r.x < -10 || r.x > WIDTH + 10 || r.y < -10 || r.y > HEIGHT + 10) {
                    this.cells = this.cells.filter((c) => c !== r.carrying);
                    this.raiders = this.raiders.filter((o) => o !== r);
                    if (this.cells.length === 0) { this.over = true; this.sounds.push('over'); return; }
                    continue;
                }
            }
            const hit = this.bullets.find((b) => dist(b.x, b.y, r.x, r.y) < 15);
            if (hit) {
                this.bullets = this.bullets.filter((b) => b !== hit);
                if (r.carrying) r.carrying.stolenBy = null;
                this.raiders = this.raiders.filter((o) => o !== r);
                this.explode(r.x, r.y);
                this.point(160);
                continue;
            }
            if (dist(r.x, r.y, this.x, this.y) < 16 && this.invulnerable <= 0) {
                this.loseLife(() => { this.x = WIDTH / 2; this.y = HEIGHT / 2 + 62; });
            }
        }
        if (this.raiders.length === 0) { this.field++; this.point(300, 'fanfare'); this.spawnWave(); }
    }

    advise() {
        const r = this.raiders.sort((a, b) => (b.carrying ? 1 : 0) - (a.carrying ? 1 : 0))[0];
        if (!r) return { x: 0, thrust: false, fire: false };
        const diff = ((Math.atan2(r.y - this.y, r.x - this.x) - this.angle + Math.PI * 3) % (Math.PI * 2)) - Math.PI;
        return { x: Math.sign(diff), thrust: Math.abs(diff) < 0.7 && dist(this.x, this.y, r.x, r.y) > 95, fire: Math.abs(diff) < 0.28 };
    }

    draw(v, state) {
        for (const c of this.cells) drawBox(v, c.x, c.y, 12, 12, 1);
        for (const r of this.raiders) {
            drawRing(v, r.x, r.y, 11, 5, this.elapsed / 200, 1.1);
            if (r.carrying) v.stroke([[r.x, r.y], [r.carrying.x, r.carrying.y]], false, 0.7);
        }
        for (const b of this.bullets) v.stroke([[b.x - 3, b.y], [b.x + 3, b.y]], false, 1);
        if (!isBlinking(this)) {
            v.at(this.x, this.y, this.angle, () => v.stroke([[11, 0], [-7, -7], [-3, 0], [-7, 7]], true, 1.15));
        }
        this.drawBursts(v);
        drawHud(v, this, state, `FUEL ${this.cells.length}`, 'DEPLETED');
    }
}

export default {
    id: 'fuel-convoy', name: 'Fuel Convoy',
    tagline: 'Guard six center fuel canisters before towing raiders drag them away.',
    like: { name: 'Rip Off', year: 1982 },
    overlay: 'rgba(102, 168, 255, 0.14)',
    buttons: ['Start', 'Snap', 'Thrust', 'Fire'],
    prompt: 'Protect the fuel.',
    games: { a: 'Defend', b: 'Swarm' },
    how: ['Turn with the stick, thrust with Button 3 or Up, fire with Button 4.', 'Button 2 cuts every active tow line.', 'Losing all six fuel canisters ends the run.'],
    scores: 'Raider 160. Wave cleared 300. Extra life at 10,000.',
    create: (o) => new FuelConvoy(o),
};
