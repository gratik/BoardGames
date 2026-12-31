import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

const FLOORS = [408, 326, 244, 162];

export class EchoTower extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = [];
        this.newTower();
    }

    newTower() {
        this.x = 58; this.tier = 0; this.y = FLOORS[0] - 12;
        this.foes = [
            { tier: 1, x: 240, vx: 62 + this.field * 10 },
            { tier: 2, x: 110, vx: -58 - this.field * 9 },
        ];
        this.jumpTimer = 0;
    }

    fire() {
        if (this.jumpTimer > 0) return;
        this.jumpTimer = 380;
        this.sounds.push('drop');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 2400;
        const hit = this.foes.find((f) => f.tier === this.tier && Math.abs(f.x - this.x) < 62);
        if (hit) {
            this.explode(hit.x, FLOORS[hit.tier] - 10);
            this.foes = this.foes.filter((o) => o !== hit);
            this.point(200, 'home');
        }
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.jumpTimer = Math.max(0, this.jumpTimer - ms);
        this.x = clamp(this.x + this.stickX * 145 * dt, 30, WIDTH - 30);

        // Climb ladders at left (x~80) and right (x~280) alternating by tier.
        const ladderX = this.tier % 2 === 0 ? WIDTH - 80 : 80;
        if ((this.stickY < -0.3 || this.thrustHeld) && Math.abs(this.x - ladderX) < 28 && this.tier < FLOORS.length - 1) {
            this.tier++;
            this.y = FLOORS[this.tier] - 12;
            this.point(60);
        }
        if (this.fireHeld) this.fire();

        for (const f of this.foes) {
            f.x += f.vx * dt;
            if (f.x < 34 || f.x > WIDTH - 34) f.vx *= -1;
            const fy = FLOORS[f.tier] - 10;
            const py = this.jumpTimer > 0 ? this.y - 24 : this.y;
            if (dist(f.x, fy, this.x, py) < 16 && this.invulnerable <= 0) {
                this.loseLife(() => this.newTower());
                return;
            }
        }
        // Rescue goal at top right.
        if (this.tier === FLOORS.length - 1 && Math.abs(this.x - WIDTH / 2) < 34) {
            this.field++;
            this.point(500, 'fanfare');
            this.newTower();
        }
    }

    advise() {
        if (this.tier === FLOORS.length - 1) return { x: Math.sign(WIDTH / 2 - this.x), y: 0, fire: false };
        const ladderX = this.tier % 2 === 0 ? WIDTH - 80 : 80;
        const near = this.foes.find((f) => f.tier === this.tier && Math.abs(f.x - this.x) < 36);
        return { x: Math.sign(ladderX - this.x), y: Math.abs(this.x - ladderX) < 26 ? -1 : 0, fire: Boolean(near), warp: Boolean(near) && this.specialCd <= 0 };
    }

    draw(v, state) {
        for (let i = 0; i < FLOORS.length; i++) {
            v.stroke([[24, FLOORS[i]], [WIDTH - 24, FLOORS[i]]], false, 1.15);
            if (i < FLOORS.length - 1) {
                const lx = i % 2 === 0 ? WIDTH - 80 : 80;
                v.stroke([[lx - 8, FLOORS[i]], [lx - 8, FLOORS[i + 1]]], false, 0.85);
                v.stroke([[lx + 8, FLOORS[i]], [lx + 8, FLOORS[i + 1]]], false, 0.85);
            }
        }
        drawBox(v, WIDTH / 2, FLOORS[3] - 18, 28, 28, 1.1);
        v.text('!', WIDTH / 2, FLOORS[3] - 13, 12, 'center');
        for (const f of this.foes) drawRing(v, f.x, FLOORS[f.tier] - 10, 9, 5, this.elapsed / 160, 1.05);
        if (!isBlinking(this)) {
            const py = this.jumpTimer > 0 ? this.y - 24 : this.y;
            v.stroke([[this.x, py - 10], [this.x + 8, py + 8], [this.x - 8, py + 8]], true, 1.2);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `FL ${this.field}`, 'CAUGHT');
    }
}

export default {
    id: 'echo-tower', name: 'Echo Tower',
    tagline: 'Climb glowing bridge tiers, leap past sentries, and free your friend.',
    like: { name: 'Spike', year: 1983 },
    overlay: 'rgba(255, 188, 92, 0.14)',
    buttons: ['Start', 'Kick', 'Climb', 'Jump'],
    prompt: 'Rescue the friend.',
    games: { a: 'Tower', b: 'Rush' },
    how: ['Run across girders with the stick and climb ladders with Up or Button 3.', 'Button 4 jumps past patrolling sentries.', 'Button 2 knocks out a nearby foe on your tier.'],
    scores: 'Floor climb 60. Foe kicked 200. Rescue 500. Extra life at 10,000.',
    create: (o) => new EchoTower(o),
};
