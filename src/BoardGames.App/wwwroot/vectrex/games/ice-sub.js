import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class IceSub extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.ping = 0;
        this.x = WIDTH / 2; this.y = HEIGHT - 96; this.spawnCd = 550;
        this.items = [];
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 3) return;
        this.reload = 220;
        this.bullets.push({ x: this.x, y: this.y - 12, vy: -220, life: 1600 });
        this.sounds.push('shot');
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 2800;
        this.ping = 1100;
        this.sounds.push('stage');
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.ping = Math.max(0, this.ping - ms);
        this.x = clamp(this.x + this.stickX * 150 * dt, 30, WIDTH - 30);
        this.y = clamp(this.y + this.stickY * 120 * dt, 92, HEIGHT - 54);
        if (this.fireHeld) this.fire();

        this.spawnCd -= ms;
        if (this.spawnCd <= 0 && this.items.length < 6) {
            this.spawnCd = Math.max(520, 1150 - this.field * 60);
            const r = this.rng();
            this.items.push({
                x: 34 + this.rng() * (WIDTH - 68),
                y: 52,
                kind: r < 0.35 ? 'diver' : r < 0.72 ? 'berg' : 'mine',
                sp: 48 + this.field * 6,
            });
        }

        this.bullets = this.bullets.filter((b) => { b.y += b.vy * dt; b.life -= ms; return b.life > 0 && b.y > 46; });

        for (const it of [...this.items]) {
            it.y += it.sp * dt;
            const hit = this.bullets.find((b) => dist(b.x, b.y, it.x, it.y) < 16);
            if (hit && it.kind !== 'diver') {
                this.bullets = this.bullets.filter((b) => b !== hit);
                this.items = this.items.filter((o) => o !== it);
                this.explode(it.x, it.y);
                this.point(120);
                this.field = 1 + Math.floor(this.score / 1200);
                continue;
            }
            if (dist(it.x, it.y, this.x, this.y) < 20) {
                this.items = this.items.filter((o) => o !== it);
                if (it.kind === 'diver') this.point(250, 'home');
                else if (this.invulnerable <= 0) { this.loseLife(() => { this.items = []; }); return; }
                continue;
            }
            if (it.y > HEIGHT - 28) this.items = this.items.filter((o) => o !== it);
        }
    }

    advise() {
        const diver = this.items.find((it) => it.kind === 'diver');
        if (diver) return { x: Math.sign(diver.x - this.x), y: 0, fire: false, warp: this.specialCd <= 0 };
        const threat = this.items.find((it) => Math.abs(it.x - this.x) < 26 && it.y < this.y);
        return { x: threat ? (threat.x > this.x ? -1 : 1) : 0, y: 0, fire: Boolean(threat) };
    }

    draw(v, state) {
        v.stroke([[16, 62], [WIDTH - 16, 62]], false, 0.7);
        if (this.ping > 0) drawRing(v, this.x, this.y, ((1100 - this.ping) / 1100) * 190, 14, 0, 0.7);
        for (const it of this.items) {
            if (it.kind === 'diver') drawRing(v, it.x, it.y, 7, 4, this.elapsed / 160, 1.1);
            else if (it.kind === 'berg') v.stroke([[it.x - 16, it.y - 6], [it.x, it.y - 16], [it.x + 16, it.y - 6], [it.x + 8, it.y + 12], [it.x - 8, it.y + 12]], true, 1.05);
            else drawBox(v, it.x, it.y, 14, 14, 1);
        }
        for (const b of this.bullets) v.stroke([[b.x, b.y - 5], [b.x, b.y + 5]], false, 1);
        if (!isBlinking(this)) {
            drawBox(v, this.x, this.y, 26, 12, 1.15);
            v.stroke([[this.x - 6, this.y - 6], [this.x - 4, this.y - 12], [this.x + 4, this.y - 12], [this.x + 6, this.y - 6]], false, 1);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `ICE ${this.field}`, 'SUB LOST');
    }
}

export default {
    id: 'ice-sub', name: 'Ice Sub',
    tagline: 'Navigate drifting pack ice, ping stranded divers, and torpedo mines.',
    like: { name: 'Polar Rescue', year: 1983 },
    overlay: 'rgba(116, 214, 255, 0.14)',
    buttons: ['Start', 'Sonar', 'Dive', 'Torp'],
    prompt: 'Rescue the crew.',
    games: { a: 'Patrol', b: 'Deep Freeze' },
    how: ['Steer beneath the ice with the stick.', 'Button 4 fires torpedoes at icebergs and mines.', 'Button 2 sends out a sonar sweep ring; scoop diamond divers.'],
    scores: 'Mine/Berg 120. Diver rescued 250. Extra sub at 10,000.',
    create: (o) => new IceSub(o),
};
