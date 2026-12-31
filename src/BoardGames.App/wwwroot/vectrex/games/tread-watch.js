import { WIDTH, HEIGHT, VectorGame, clamp, wrap, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

const BLOCKS = [
    { x: 95, y: 150, w: 56, h: 36 },
    { x: 265, y: 150, w: 56, h: 36 },
    { x: 180, y: 245, w: 68, h: 40 },
    { x: 95, y: 345, w: 56, h: 36 },
    { x: 265, y: 345, w: 56, h: 36 },
];

const inBlock = (x, y, pad = 0) => BLOCKS.some((b) => Math.abs(x - b.x) < b.w / 2 + pad && Math.abs(y - b.y) < b.h / 2 + pad);

export class TreadWatch extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.es = [];
        this.x = 180; this.y = 415; this.angle = -Math.PI / 2;
        this.spawnWave();
    }

    spawnWave() {
        this.enemies = Array.from({ length: 2 + Math.min(3, this.field) }, (_, i) => ({
            x: i % 2 ? 40 : WIDTH - 40,
            y: 70 + i * 50,
            vx: (i % 2 ? 1 : -1) * (34 + this.field * 6),
            vy: 18,
            kind: i === 0 ? 'chopper' : 'jeep',
            shotCd: 1200 + i * 400,
        }));
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 220;
        this.bullets.push({ x: this.x + Math.cos(this.angle) * 14, y: this.y + Math.sin(this.angle) * 14, vx: Math.cos(this.angle) * 260, vy: Math.sin(this.angle) * 260, life: 1200 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3500;
        this.es = [];
        this.explode(this.x, this.y);
        this.point(50, 'stage');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        if (this.stickX) this.angle += this.stickX * 3.1 * dt;
        const drive = this.thrustHeld ? 1 : Math.max(0, -this.stickY);
        if (drive > 0) {
            const nx = wrap(this.x + Math.cos(this.angle) * 95 * dt, WIDTH);
            const ny = clamp(this.y + Math.sin(this.angle) * 95 * dt, 44, HEIGHT - 40);
            if (!inBlock(nx, ny, 9)) { this.x = nx; this.y = ny; }
        }
        if (this.fireHeld) this.fire();

        this.bullets = this.bullets.filter((b) => {
            b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms;
            return b.life > 0 && b.x > 0 && b.x < WIDTH && b.y > 0 && b.y < HEIGHT && !inBlock(b.x, b.y);
        });
        this.es = this.es.filter((b) => {
            b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms;
            if (dist(b.x, b.y, this.x, this.y) < 12 && this.invulnerable <= 0) {
                this.loseLife(() => { this.x = 180; this.y = 415; this.es = []; });
                return false;
            }
            return b.life > 0 && b.x > 0 && b.x < WIDTH && b.y > 0 && b.y < HEIGHT && !inBlock(b.x, b.y);
        });

        for (const e of [...this.enemies]) {
            const a = Math.atan2(this.y - e.y, this.x - e.x);
            const sp = (e.kind === 'chopper' ? 42 : 34) + this.field * 4;
            const nx = wrap(e.x + Math.cos(a) * sp * dt, WIDTH);
            const ny = clamp(e.y + Math.sin(a) * sp * dt, 48, HEIGHT - 44);
            if (e.kind === 'chopper' || !inBlock(nx, ny, 10)) { e.x = nx; e.y = ny; }
            else { e.x = wrap(e.x + Math.cos(a + 1.4) * sp * dt, WIDTH); }
            e.shotCd -= ms;
            if (e.shotCd <= 0) {
                e.shotCd = Math.max(900, 1900 - this.field * 90);
                this.es.push({ x: e.x, y: e.y, vx: Math.cos(a) * 145, vy: Math.sin(a) * 145, life: 2200 });
            }
            const hit = this.bullets.find((b) => dist(b.x, b.y, e.x, e.y) < 14);
            if (hit) {
                this.bullets = this.bullets.filter((b) => b !== hit);
                this.enemies = this.enemies.filter((o) => o !== e);
                this.explode(e.x, e.y);
                this.point(e.kind === 'chopper' ? 400 : 200);
                continue;
            }
            if (dist(e.x, e.y, this.x, this.y) < 16 && this.invulnerable <= 0) {
                this.loseLife(() => { this.x = 180; this.y = 415; this.es = []; });
            }
        }
        if (this.enemies.length === 0) { this.field++; this.point(300, 'fanfare'); this.spawnWave(); }
    }

    advise() {
        const t = this.enemies[0];
        if (!t) return { x: 0, thrust: false, fire: false, warp: false };
        const diff = ((Math.atan2(t.y - this.y, t.x - this.x) - this.angle + Math.PI * 3) % (Math.PI * 2)) - Math.PI;
        return { x: Math.sign(diff), thrust: Math.abs(diff) < 0.6 && dist(this.x, this.y, t.x, t.y) > 120, fire: Math.abs(diff) < 0.28, warp: this.es.length >= 3 && this.specialCd <= 0 };
    }

    draw(v, state) {
        for (const b of BLOCKS) drawBox(v, b.x, b.y, b.w, b.h, 1.1);
        for (const e of this.enemies) {
            if (e.kind === 'chopper') {
                drawRing(v, e.x, e.y, 11, 6, this.elapsed / 180, 1);
                v.stroke([[e.x - 16, e.y], [e.x + 16, e.y]], false, 0.8);
            } else {
                drawBox(v, e.x, e.y, 18, 13, 1);
            }
        }
        for (const b of this.bullets) v.stroke([[b.x - 3, b.y], [b.x + 3, b.y]], false, 1);
        for (const b of this.es) drawRing(v, b.x, b.y, 3, 4, 0, 0.9);
        if (!isBlinking(this)) {
            v.at(this.x, this.y, this.angle, () => {
                v.stroke([[-9, -7], [8, -7], [8, 7], [-9, 7], [-9, -7]], true, 1.15);
                v.stroke([[0, 0], [15, 0]], false, 1.15);
            });
        }
        this.drawBursts(v);
        drawHud(v, this, state);
    }
}

export default {
    id: 'tread-watch', name: 'Tread Watch',
    tagline: 'Outflank raiding jeeps and gunships between glowing town blocks.',
    like: { name: 'Armor Attack', year: 1982 },
    overlay: 'rgba(255, 179, 71, 0.14)',
    buttons: ['Start', 'Clear', 'Drive', 'Fire'],
    prompt: 'Hold the blocks.',
    games: { a: 'Skirmish', b: 'Siege' },
    how: ['Turn with the stick and hold Button 3 or Up to drive.', 'Button 4 fires straight ahead.', 'Button 2 clears incoming enemy shells.'],
    scores: 'Jeep 200. Gunship 400. Wave cleared 300. Bonus tank at 10,000.',
    create: (o) => new TreadWatch(o),
};
