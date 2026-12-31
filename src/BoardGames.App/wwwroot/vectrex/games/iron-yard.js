import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class IronYard extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.scroll = 0; this.yard = 0;
        this.x = WIDTH / 2; this.y = HEIGHT - 84;
        this.spawnWave();
    }

    spawnWave() {
        this.defenders = Array.from({ length: 4 + Math.min(4, this.field) }, (_, i) => ({
            x: 42 + ((i * 73) % (WIDTH - 84)),
            y: 60 + i * 52,
            sp: 48 + this.field * 8,
        }));
    }

    fire() {
        if (this.specialCd > 0) return;
        this.specialCd = 1800;
        this.y = Math.max(80, this.y - 42);
        this.point(25, 'shot');
    }

    special() { this.fire(); }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.scroll = (this.scroll + 60 * dt) % 48;
        this.x = clamp(this.x + this.stickX * 165 * dt, 24, WIDTH - 24);
        this.y = clamp(this.y + this.stickY * 120 * dt, 80, HEIGHT - 50);

        for (const d of this.defenders) {
            d.y += d.sp * dt;
            d.x += Math.sign(this.x - d.x) * (34 + this.field * 4) * dt;
            if (d.y > HEIGHT + 20) {
                d.y = 40;
                d.x = 30 + this.rng() * (WIDTH - 60);
                this.yard += 10;
                this.point(50);
                if (this.yard >= 100) { this.yard = 0; this.field++; this.point(500, 'fanfare'); this.spawnWave(); break; }
            }
            if (dist(d.x, d.y, this.x, this.y) < 18 && this.invulnerable <= 0) {
                this.loseLife(() => { this.x = WIDTH / 2; this.y = HEIGHT - 84; this.spawnWave(); });
                return;
            }
        }
    }

    advise() {
        const threat = this.defenders.filter((d) => d.y < this.y + 10 && d.y > this.y - 120).sort((a, b) => b.y - a.y)[0];
        if (!threat) return { x: 0, y: 0, fire: false };
        const dx = threat.x > this.x ? -1 : 1;
        return { x: this.x < 48 ? 1 : this.x > WIDTH - 48 ? -1 : dx, y: 0, fire: dist(threat.x, threat.y, this.x, this.y) < 48 && this.specialCd <= 0 };
    }

    draw(v, state) {
        for (let y = 40 + this.scroll; y < HEIGHT - 32; y += 48) {
            v.stroke([[18, y], [WIDTH - 18, y]], false, 0.55);
        }
        v.stroke([[18, 40], [18, HEIGHT - 32]], false, 1);
        v.stroke([[WIDTH - 18, 40], [WIDTH - 18, HEIGHT - 32]], false, 1);
        for (const d of this.defenders) {
            drawBox(v, d.x, d.y, 18, 18, 1);
            v.stroke([[d.x - 10, d.y - 9], [d.x + 10, d.y + 9]], false, 0.7);
        }
        if (!isBlinking(this)) {
            drawRing(v, this.x, this.y, 10, 6, this.elapsed / 150, 1.15);
            v.stroke([[this.x, this.y - 14], [this.x, this.y + 14]], false, 1);
        }
        this.drawBursts(v);
        drawHud(v, this, state, `${this.yard}YD`, 'TACKLED');
    }
}

export default {
    id: 'iron-yard', name: 'Iron Yard',
    tagline: 'Weave past rushing tacklers and break through for a hundred-yard touchdown.',
    like: { name: 'Blitz!', year: 1982 },
    overlay: 'rgba(107, 255, 149, 0.14)',
    buttons: ['Start', 'Dash', 'Run', 'Dash'],
    prompt: 'Reach the end zone.',
    games: { a: 'Kickoff', b: 'Pro' },
    how: ['Dodge tacklers with the stick.', 'Button 4 or Button 2 dashes forward.', 'Reach 100 yards for a touchdown bonus.'],
    scores: '10 yards passed 50. Touchdown 500. Extra life at 10,000.',
    create: (o) => new IronYard(o),
};
