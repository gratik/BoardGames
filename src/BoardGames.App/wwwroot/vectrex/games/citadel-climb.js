import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class CitadelClimb extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.es = [];
        this.newTier();
    }

    newTier() {
        this.x = WIDTH / 2; this.y = HEIGHT - 68;
        this.shield = 0; this.bullets = []; this.es = [];
        this.keeper = { x: WIDTH / 2, vx: 62 + this.field * 10, hp: 3 + Math.min(4, this.field), cd: 900 };
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 180;
        this.bullets.push({ x: this.x, y: this.y - 12, vx: this.stickX * 130, vy: -260, life: 1600 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 3800;
        this.shield = 1600;
        this.sounds.push('stage');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.shield = Math.max(0, this.shield - ms);
        this.x = clamp(this.x + this.stickX * 165 * dt, 58, WIDTH - 58);
        this.y = clamp(this.y + this.stickY * 110 * dt, 180, HEIGHT - 54);
        if (this.fireHeld) this.fire();

        const k = this.keeper;
        k.x += k.vx * dt;
        if (k.x < 78 || k.x > WIDTH - 78) k.vx *= -1;
        k.cd -= ms;
        if (k.cd <= 0) {
            k.cd = Math.max(600, 1250 - this.field * 70);
            this.es.push({ x: k.x, y: 112, vx: (this.x - k.x) * 0.45, vy: 130 + this.field * 12, life: 3200 });
        }

        this.bullets = this.bullets.filter((b) => {
            b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms;
            if (b.x < 52 || b.x > WIDTH - 52) b.vx *= -1;
            if (dist(b.x, b.y, k.x, 96) < 22) {
                k.hp--;
                this.explode(k.x, 96);
                this.point(160);
                if (k.hp <= 0) { this.field++; this.point(450, 'fanfare'); this.newTier(); }
                return false;
            }
            return b.life > 0 && b.y > 54;
        });

        this.es = this.es.filter((e) => {
            e.x += e.vx * dt; e.y += e.vy * dt; e.life -= ms;
            if (e.x < 52 || e.x > WIDTH - 52) e.vx *= -1;
            if (dist(e.x, e.y, this.x, this.y) < 16) {
                if (this.shield > 0) { e.vy *= -1; this.point(40); return true; }
                if (this.invulnerable <= 0) { this.loseLife(() => this.newTier()); return false; }
            }
            return e.life > 0 && e.y < HEIGHT - 32;
        });
    }

    advise() {
        const threat = this.es.find((e) => e.y > this.y - 120 && Math.abs(e.x - this.x) < 28);
        return { x: threat ? (threat.x > this.x ? -1 : 1) : Math.sign(this.keeper.x - this.x), y: 0, fire: true, warp: Boolean(threat) && this.specialCd <= 0 };
    }

    draw(v, state) {
        v.stroke([[98, 56], [42, HEIGHT - 38]], false, 1);
        v.stroke([[WIDTH - 98, 56], [WIDTH - 42, HEIGHT - 38]], false, 1);
        drawBox(v, this.keeper.x, 96, 36, 20, 1.2);
        v.text(`HP ${this.keeper.hp}`, WIDTH / 2, 68, 9, 'center');
        for (const b of this.bullets) v.stroke([[b.x, b.y - 4], [b.x, b.y + 4]], false, 1);
        for (const e of this.es) drawRing(v, e.x, e.y, 5, 5, this.elapsed / 120, 1);
        if (!isBlinking(this)) {
            if (this.shield > 0) drawRing(v, this.x, this.y, 16, 10, this.elapsed / 100, 1);
            v.stroke([[this.x, this.y - 12], [this.x + 10, this.y + 8], [this.x - 10, this.y + 8]], true, 1.15);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `T ${this.field}`, 'DEFEATED');
    }
}

export default {
    id: 'citadel-climb', name: 'Citadel Climb',
    tagline: 'Ricochet bolts up the citadel walls and topple the summit keeper.',
    like: { name: 'Fortress of Narzod', year: 1983 },
    overlay: 'rgba(145, 255, 128, 0.14)',
    buttons: ['Start', 'Shield', 'Move', 'Fire'],
    prompt: 'Breach the citadel.',
    games: { a: 'Siege', b: 'Keep' },
    how: ['Slide along the corridor walls with the stick.', 'Button 4 fires bouncing bolts up at the keeper.', 'Button 2 raises a brief reflecting shield.'],
    scores: 'Keeper hit 160. Tier cleared 450. Extra life at 10,000.',
    create: (o) => new CitadelClimb(o),
};
