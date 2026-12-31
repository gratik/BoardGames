export const WIDTH = 360;
export const HEIGHT = 480;

const TAU = Math.PI * 2;
const SHIPS = 3;
const EXTRA_AT = 10000;
const RINGS = [22, 14, 8];
const SCORES = {
    floating: [100, 135, 200],
    fireball: [325, 360, 425],
    magnetic: [500, 535, 600],
    combined: [750, 785, 850],
};

const wrap = (n, edge) => ((n % edge) + edge) % edge;
const distance = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
const turnTowards = (a, b, most) => {
    const difference = ((b - a + Math.PI * 3) % TAU) - Math.PI;
    return a + Math.max(-most, Math.min(most, difference));
};

/** A continuous-space vector game. It has no browser code, so its rules can be played in Node. */
export class StarSapper {
    constructor({ mode = 'a', rng = Math.random } = {}) {
        this.mode = mode;
        this.rng = rng;
        this.score = 0;
        this.lives = SHIPS;
        this.field = 1;
        this.over = false;
        this.sounds = [];
        this.stick = 0;
        this.thrustHeld = false;
        this.fireHeld = false;
        this.reload = 0;
        this.warpAt = 0;
        this.fieldWait = 0;
        this.invulnerable = 1800;
        this.elapsed = 0;
        this.bonus = false;
        this.ship = this.newShip();
        this.bullets = [];
        this.fireballs = [];
        this.mines = [];
        this.bursts = [];
        this.layer = null;
        this.seedField();
    }

    newShip() { return { x: WIDTH / 2, y: HEIGHT / 2, angle: -Math.PI / 2, vx: 0, vy: 0 }; }

    point(points, sound = 'point') {
        const before = this.score;
        this.score += points;
        this.sounds.push(sound);
        if (!this.bonus && before < EXTRA_AT && this.score >= EXTRA_AT) {
            this.bonus = true;
            this.lives++;
            this.sounds.push('forgiven');
        }
    }

    mineType(index) {
        const harder = this.field - 1;
        if (harder === 0) return 'floating';
        const kinds = harder < 4
            ? ['floating', 'floating', 'fireball']
            : harder < 8
                ? ['floating', 'fireball', 'magnetic']
                : ['fireball', 'magnetic', 'combined'];
        return kinds[index % kinds.length];
    }

    makeMine(size, x, y, type, angle = this.rng() * TAU) {
        const pace = 24 + this.field * 4 + (this.mode === 'b' ? 18 : 0);
        return { size, x, y, type, angle, vx: Math.cos(angle) * pace, vy: Math.sin(angle) * pace, spin: (this.rng() - 0.5) * 2.5 };
    }

    seedField() {
        this.bullets = [];
        this.fireballs = [];
        this.bursts = [];
        this.mines = Array.from({ length: 4 }, (_, i) => {
            const angle = (i + 0.5) * TAU / 4;
            const radius = i % 2 ? 132 : 108;
            return this.makeMine(0, WIDTH / 2 + Math.cos(angle) * radius, HEIGHT / 2 + Math.sin(angle) * radius * 1.35, this.mineType(i), angle + Math.PI / 2);
        });
        this.layer = null;
        this.fieldWait = 0;
    }

    /** The analogue stick is -1..1; left and right turn, a small upward component adds thrust. */
    lean(x, y = 0) {
        this.stick = Math.max(-1, Math.min(1, x || 0));
        this.stickThrust = Math.max(0, Math.min(1, -(y || 0)));
    }

    hold(button, down) {
        if (button === 'thrust') this.thrustHeld = down;
        if (button === 'fire') this.fireHeld = down;
    }

    press(button) {
        if (this.over || this.fieldWait < 0) return;
        if (button === 'fire') this.fire();
        if (button === 'thrust') this.thrustHeld = true;
        if (button === 'warp') this.warp();
        if (button === 'one' && this.over) this.restart();
    }

    fire() {
        if (this.reload > 0 || this.bullets.length >= 5 || this.invulnerable > 1650) return;
        const ship = this.ship;
        const speed = 260;
        this.bullets.push({ x: ship.x + Math.cos(ship.angle) * 13, y: ship.y + Math.sin(ship.angle) * 13, vx: ship.vx + Math.cos(ship.angle) * speed, vy: ship.vy + Math.sin(ship.angle) * speed, life: 850 });
        this.reload = this.mode === 'b' ? 150 : 190;
        this.sounds.push('shot');
    }

    warp() {
        if (this.warpAt > 0) return;
        let at = null;
        for (let tries = 0; tries < 20; tries++) {
            const candidate = { x: 26 + this.rng() * (WIDTH - 52), y: 42 + this.rng() * (HEIGHT - 84) };
            if (this.mines.every((m) => distance(candidate, m) > RINGS[m.size] + 44) && this.fireballs.every((f) => distance(candidate, f) > 50)) {
                at = candidate;
                break;
            }
        }
        if (!at) at = { x: this.rng() * WIDTH, y: this.rng() * HEIGHT };
        Object.assign(this.ship, at, { vx: 0, vy: 0 });
        this.invulnerable = Math.max(this.invulnerable, 700);
        this.warpAt = 2600;
        this.sounds.push('drop');
    }

    update(ms) {
        if (this.over) return;
        const dt = Math.min(ms, 50) / 1000;
        this.reload -= ms;
        this.warpAt -= ms;
        this.invulnerable -= ms;
        for (const burst of this.bursts) burst.life -= ms;
        this.bursts = this.bursts.filter((b) => b.life > 0);

        if (this.fireHeld) this.fire();
        this.ship.angle = wrap(this.ship.angle + this.stick * 4.1 * dt, TAU);
        if (this.thrustHeld || this.stickThrust > 0) {
            const acceleration = 105 * (this.thrustHeld ? 1 : this.stickThrust);
            this.ship.vx += Math.cos(this.ship.angle) * acceleration * dt;
            this.ship.vy += Math.sin(this.ship.angle) * acceleration * dt;
            if (Math.floor((this.elapsed + ms) / 120) !== Math.floor(this.elapsed / 120)) this.sounds.push('low');
        }
        const drag = Math.pow(0.985, dt * 60);
        this.ship.vx *= drag;
        this.ship.vy *= drag;
        const speed = Math.hypot(this.ship.vx, this.ship.vy);
        if (speed > 175) { this.ship.vx *= 175 / speed; this.ship.vy *= 175 / speed; }
        this.move(this.ship, dt);

        for (const mine of this.mines) {
            if (mine.type === 'magnetic' || mine.type === 'combined') {
                const aim = Math.atan2(this.ship.y - mine.y, this.ship.x - mine.x);
                mine.angle = turnTowards(mine.angle, aim, (0.24 + this.field * 0.015) * dt);
                const pull = 12 + mine.size * 5;
                mine.vx += Math.cos(mine.angle) * pull * dt;
                mine.vy += Math.sin(mine.angle) * pull * dt;
            }
            this.move(mine, dt);
            mine.angle += mine.spin * dt;
        }
        this.advanceShots(this.bullets, dt);
        this.advanceShots(this.fireballs, dt);
        if (this.fireballs.length) {
            for (const fireball of this.fireballs) {
                const aim = Math.atan2(this.ship.y - fireball.y, this.ship.x - fireball.x);
                fireball.angle = turnTowards(fireball.angle, aim, 1.15 * dt);
                const speed = Math.hypot(fireball.vx, fireball.vy) || 95;
                fireball.vx = Math.cos(fireball.angle) * speed;
                fireball.vy = Math.sin(fireball.angle) * speed;
                this.move(fireball, dt);
            }
        }
        if (this.layer) this.advanceLayer(dt);

        this.collideShots();
        if (this.invulnerable <= 0 && (this.mines.some((m) => distance(m, this.ship) < RINGS[m.size] + 8) ||
            this.fireballs.some((f) => distance(f, this.ship) < 13))) this.loseShip();

        if (!this.mines.length && !this.fireballs.length && !this.layer && this.fieldWait === 0) {
            this.fieldWait = 1600;
            this.point(250 * this.field, 'fanfare');
        }
        if (this.fieldWait > 0) {
            this.fieldWait -= ms;
            if (this.fieldWait <= 0) {
                this.field++;
                this.fieldWait = 0;
                this.seedField();
                if (this.field % 3 === 0) this.layer = { x: -40, y: 64 + this.rng() * (HEIGHT - 128), vx: 38 + this.field * 2, alive: true };
                this.invulnerable = 800;
            }
        }
        this.elapsed += ms;
    }

    move(thing, dt) {
        thing.x = wrap(thing.x + thing.vx * dt, WIDTH);
        thing.y = wrap(thing.y + thing.vy * dt, HEIGHT);
    }

    advanceShots(shots, dt) {
        for (const shot of shots) { this.move(shot, dt); shot.life -= dt * 1000; }
        if (shots === this.bullets) this.bullets = shots.filter((s) => s.life > 0);
        else this.fireballs = shots.filter((s) => s.life > 0);
    }

    advanceLayer(dt) {
        this.layer.x += this.layer.vx * dt;
        if (this.layer.x > WIDTH + 45) this.layer = null;
    }

    collideShots() {
        for (const bullet of [...this.bullets]) {
            const mine = this.mines.find((m) => distance(m, bullet) < RINGS[m.size] + 3);
            if (mine) {
                this.bullets = this.bullets.filter((b) => b !== bullet);
                this.destroyMine(mine);
                continue;
            }
            const fireball = this.fireballs.find((f) => distance(f, bullet) < 10);
            if (fireball) {
                this.fireballs = this.fireballs.filter((f) => f !== fireball);
                this.bullets = this.bullets.filter((b) => b !== bullet);
                this.explode(fireball.x, fireball.y);
                this.point(110);
                continue;
            }
            if (this.layer && Math.hypot(this.layer.x - bullet.x, this.layer.y - bullet.y) < 24) {
                this.bullets = this.bullets.filter((b) => b !== bullet);
                this.explode(this.layer.x, this.layer.y);
                this.point(1000, 'fanfare');
                this.layer = null;
            }
        }
    }

    destroyMine(mine) {
        this.mines = this.mines.filter((m) => m !== mine);
        this.point(SCORES[mine.type][mine.size]);
        this.explode(mine.x, mine.y);
        if (mine.type === 'fireball' || mine.type === 'combined') {
            const aim = Math.atan2(this.ship.y - mine.y, this.ship.x - mine.x);
            this.fireballs.push({ x: mine.x, y: mine.y, angle: aim, vx: Math.cos(aim) * 108, vy: Math.sin(aim) * 108, life: 7000 });
        }
        if (mine.size >= 2) return;
        for (const side of [-1, 1]) {
            const angle = mine.angle + side * 1.1;
            const child = this.makeMine(mine.size + 1, mine.x + side * 7, mine.y, mine.type, angle);
            const burst = 1 + 0.1 * mine.size;
            child.vx *= burst;
            child.vy *= burst;
            this.mines.push(child);
        }
    }

    explode(x, y) {
        this.bursts.push({ x, y, life: 240 });
        this.sounds.push('rattle');
    }

    loseShip() {
        this.explode(this.ship.x, this.ship.y);
        this.lives--;
        this.sounds.push('miss');
        this.bullets = [];
        this.fireballs = [];
        if (this.lives <= 0) { this.over = true; this.sounds.push('over'); return; }
        this.ship = this.newShip();
        this.invulnerable = 1800;
    }

    restart() {
        this.score = 0;
        this.lives = SHIPS;
        this.field = 1;
        this.over = false;
        this.bonus = false;
        this.elapsed = 0;
        this.ship = this.newShip();
        this.invulnerable = 1800;
        this.seedField();
    }

    advise() {
        const targets = [...this.mines].sort((a, b) => distance(a, this.ship) - distance(b, this.ship));
        const target = targets[0];
        if (!target) return { rotate: 0, thrust: false, fire: false, warp: this.invulnerable < 0 && this.fireballs.length > 1 };
        const targetAngle = Math.atan2(target.y - this.ship.y, target.x - this.ship.x);
        const difference = ((targetAngle - this.ship.angle + Math.PI * 3) % TAU) - Math.PI;
        const danger = this.mines.some((m) => distance(m, this.ship) < RINGS[m.size] + 35) || this.fireballs.some((f) => distance(f, this.ship) < 40);
        return { rotate: Math.sign(difference), thrust: Math.abs(difference) < 0.7 && distance(target, this.ship) > 120, fire: Math.abs(difference) < 0.22, warp: danger && this.warpAt <= 0 };
    }
}

export default {
    id: 'star-sapper',
    name: 'Star Sapper',
    tagline: 'One survey ship, four iron stars, and a lane that will not clear itself.',
    like: { name: 'Mine Storm', year: 1982 },
    buttons: ['Start', 'Warp', 'Thrust', 'Fire'],
    prompt: 'Clear the lane.',
    games: { a: 'Patrol', b: 'Storm' },
    how: [
        'Turn with the analogue stick. Button 3, or the up side of the stick, thrusts; inertia carries on after you let go.',
        'Button 4 fires. A large mine becomes two medium mines, and each medium mine becomes two small ones. The lane clears when the whole chain is gone.',
        'Button 2 warps the ship somewhere else. It can save you, but its three-second recharge makes it a last resort.',
        'Later fields add fireballs that launch on impact, magnetic mines that bend towards the ship, and the rare combined mine. A wandering minelayer is worth 1,000 points.',
        'A ship is lost on contact. Three are supplied at the start, with another at 10,000 points.',
    ],
    scores: 'Floating mines 100, 135, 200. Fireball mines 325, 360, 425. Magnetic mines 500, 535, 600. Combined mines 750, 785, 850, by size. Fireball 110; minelayer 1,000; cleared field 250 times its number.',
    create: (options) => new StarSapper(options),
};
