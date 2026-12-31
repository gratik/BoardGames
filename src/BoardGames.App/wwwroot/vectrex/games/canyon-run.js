import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawHud, isBlinking } from '../arcade.js';

export class CanyonRun extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.bullets = []; this.bombs = [];
        this.x = 64; this.y = 200; this.fuel = 100; this.scroll = 0; this.spawnCd = 450;
        this.targets = [];
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 4) return;
        this.reload = 170;
        this.bullets.push({ x: this.x + 12, y: this.y, vx: 260, vy: 0, life: 1300 });
        this.sounds.push('shot');
    }

    special() {
        if (this.bombs.length >= 2) return;
        this.bombs.push({ x: this.x + 4, y: this.y + 8, vx: 70, vy: 120, life: 2200 });
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 120 * dt, 24, WIDTH - 140);
        this.y = clamp(this.y + this.stickY * 140 * dt, 62, HEIGHT - 108);
        this.scroll = (this.scroll + 95 * dt) % 40;
        this.fuel = Math.max(0, this.fuel - (this.mode === 'b' ? 3.8 : 2.9) * dt);
        if (this.fuel <= 0) { this.loseLife(() => { this.fuel = 100; this.y = 200; }); return; }
        if (this.fireHeld) this.fire();

        this.spawnCd -= ms;
        if (this.spawnCd <= 0) {
            this.spawnCd = Math.max(480, 950 - this.field * 60);
            const r = this.rng();
            this.targets.push({
                x: WIDTH + 12,
                y: r < 0.35 ? 110 + this.rng() * 140 : HEIGHT - 92,
                kind: r < 0.35 ? 'saucer' : r < 0.65 ? 'fuel' : 'rocket',
            });
        }
        this.bullets = this.bullets.filter((b) => { b.x += b.vx * dt; b.life -= ms; return b.life > 0 && b.x < WIDTH + 10; });
        this.bombs = this.bombs.filter((b) => { b.x += b.vx * dt; b.y += b.vy * dt; b.life -= ms; return b.life > 0 && b.y < HEIGHT - 60; });

        for (const t of [...this.targets]) {
            t.x -= (t.kind === 'saucer' ? 125 : 88) * dt;
            if (t.kind === 'rocket' && t.x < 210) t.y -= 54 * dt;
            const shot = [...this.bullets, ...this.bombs].find((b) => dist(b.x, b.y, t.x, t.y) < 16);
            if (shot) {
                this.bullets = this.bullets.filter((b) => b !== shot);
                this.bombs = this.bombs.filter((b) => b !== shot);
                this.targets = this.targets.filter((o) => o !== t);
                this.explode(t.x, t.y);
                if (t.kind === 'fuel') { this.fuel = Math.min(100, this.fuel + 28); this.point(150, 'home'); }
                else this.point(t.kind === 'saucer' ? 120 : 80);
                continue;
            }
            if (dist(t.x, t.y, this.x, this.y) < 16 && this.invulnerable <= 0) {
                this.targets = this.targets.filter((o) => o !== t);
                this.loseLife(() => { this.fuel = 100; this.y = 200; });
                return;
            }
            if (t.x < -20) this.targets = this.targets.filter((o) => o !== t);
        }
        this.field = 1 + Math.floor(this.score / 1500);
    }

    advise() {
        const threat = this.targets.find((t) => t.x > this.x && Math.abs(t.y - this.y) < 28);
        return { x: 0, y: this.y > 260 ? -1 : this.y < 140 ? 1 : 0, fire: Boolean(threat || this.targets.length), warp: this.targets.some((t) => t.y > this.y + 40 && Math.abs(t.x - this.x) < 110) };
    }

    draw(v, state) {
        const top = [], bot = [];
        for (let i = 0; i <= 10; i++) {
            const x = i * 40 - this.scroll;
            top.push([x, 48 + Math.sin(i * 1.1 + this.elapsed / 900) * 14]);
            bot.push([x, HEIGHT - 76 + Math.cos(i * 0.9 + this.elapsed / 700) * 10]);
        }
        v.stroke(top, false, 1); v.stroke(bot, false, 1);
        for (const t of this.targets) {
            if (t.kind === 'fuel') { drawBox(v, t.x, t.y, 16, 16, 1); v.text('F', t.x, t.y + 4, 9, 'center'); }
            else if (t.kind === 'rocket') v.stroke([[t.x, t.y - 12], [t.x + 6, t.y + 8], [t.x - 6, t.y + 8]], true, 1);
            else v.stroke([[t.x - 10, t.y], [t.x, t.y - 7], [t.x + 10, t.y], [t.x, t.y + 7]], true, 1);
        }
        for (const b of this.bullets) v.stroke([[b.x - 4, b.y], [b.x + 4, b.y]], false, 1);
        for (const b of this.bombs) v.stroke([[b.x - 2, b.y - 2], [b.x + 2, b.y + 2]], false, 1);
        if (!isBlinking(this)) {
            v.stroke([[this.x - 10, this.y - 6], [this.x + 14, this.y], [this.x - 10, this.y + 6], [this.x - 6, this.y]], true, 1.15);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `F ${Math.ceil(this.fuel)}`);
    }
}

export default {
    id: 'canyon-run', name: 'Canyon Run',
    tagline: 'Skim the glowing cavern, bomb fuel depots, and blast launching rockets.',
    like: { name: 'Scramble', year: 1982 },
    overlay: 'rgba(255, 160, 122, 0.14)',
    buttons: ['Start', 'Bomb', 'Fly', 'Fire'],
    prompt: 'Watch your fuel.',
    games: { a: 'Patrol', b: 'Gauntlet' },
    how: ['Fly with the stick.', 'Button 4 fires forward lasers; Button 2 drops bombs onto fuel tanks and rockets.', 'Keep your fuel topped up by hitting F depots.'],
    scores: 'Rocket 80. Saucer 120. Fuel depot 150. Extra life at 10,000.',
    create: (o) => new CanyonRun(o),
};
