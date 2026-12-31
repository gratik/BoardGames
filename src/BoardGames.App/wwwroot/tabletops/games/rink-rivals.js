import { Machine } from '../machine.js';
import { CYAN, RED, AMBER, GREEN, BLUE, digitPlaces, number } from '../glow.js';

// Glowing ice-rink shootout: skate left and right defending your goal crease,
// deflect the amber puck back past the red rival, and raise a crease Wall when pressed.
const LANES = 7;
const ROWS = 5;
const MAX_WALLS = 2;
const GRACE = 1200;

class RinkRivals extends Machine {
    constructor(options) {
        super(options);
        this.period = 0;
        this.restart();
    }

    restart() {
        this.x = 2;
        this.foeX = 3;
        this.puck = { x: 3, y: 1, dx: 1, dy: 1 };
        this.walls = MAX_WALLS;
        this.wallTime = 0;
        this.slapTime = 0;
        this.bursts = [];
        this.grace = GRACE;
        this.goals = 0;
    }

    beatMs() {
        const base = this.mode === 'b' ? 320 : 410;
        return Math.max(150, base / (1 + this.period * 0.14));
    }

    passing(ms) {
        this.grace = Math.max(0, this.grace - ms);
        this.wallTime = Math.max(0, this.wallTime - ms);
        this.slapTime = Math.max(0, this.slapTime - ms);
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.stick.dx) {
            this.every('move', 100, ms, () => this.steer());
        }
    }

    steer() {
        if (this.stick.dx) {
            this.x = Math.max(0, Math.min(LANES - 1, this.x + this.stick.dx));
        }
    }

    button(b) {
        if (b === 'fire') this.slap();
        else if (b === 'drop') this.useWall();
    }

    slap() {
        if (this.hold > 0) return;
        this.slapTime = 160;
        if (this.puck.y >= ROWS - 2 && Math.abs(this.puck.x - this.x) <= 1 && this.puck.dy > 0) {
            this.puck.dy = -1;
            this.puck.dx = this.x < 3 ? 1 : this.x > 3 ? -1 : (this.rng() < 0.5 ? -1 : 1);
            this.bursts.push({ x: this.puck.x, y: this.puck.y, left: 180 });
            this.point(110, 'home');
        }
    }

    useWall() {
        if (this.walls <= 0 || this.wallTime > 0 || this.hold > 0) return;
        this.walls--;
        this.wallTime = 2400;
        this.sounds.push('stage');
    }

    serve(dy = 1) {
        this.puck = {
            x: 1 + Math.floor(this.rng() * (LANES - 2)),
            y: dy > 0 ? 1 : ROWS - 2,
            dx: this.rng() < 0.5 ? -1 : 1,
            dy,
        };
    }

    beat() {
        if (this.hold > 0) return;
        // Rival skater chases the puck with a slight human miss chance.
        const d = this.puck.x - this.foeX;
        if (d !== 0 && this.rng() < (this.mode === 'b' ? 0.72 : 0.55)) {
            this.foeX += Math.sign(d);
        }

        let nx = this.puck.x + this.puck.dx;
        if (nx < 0 || nx >= LANES) {
            this.puck.dx *= -1;
            nx = this.puck.x + this.puck.dx;
        }
        const ny = this.puck.y + this.puck.dy;

        if (ny <= 0) {
            if (Math.abs(nx - this.foeX) <= 0) {
                this.puck.x = nx;
                this.puck.y = 0;
                this.puck.dy = 1;
                this.point(50);
            } else {
                this.goals++;
                this.bursts.push({ x: nx, y: 0, left: 260 });
                this.point(220, 'fanfare');
                if (this.goals >= 4) {
                    this.goals = 0;
                    this.period++;
                    this.walls = Math.min(MAX_WALLS, this.walls + 1);
                }
                this.serve(1);
            }
            return;
        }

        if (ny >= ROWS - 1) {
            if (Math.abs(nx - this.x) <= 1 || this.wallTime > 0) {
                this.puck.x = nx;
                this.puck.y = ROWS - 2;
                this.puck.dy = -1;
                this.puck.dx = this.wallTime > 0 ? this.puck.dx : (nx < this.x ? -1 : nx > this.x ? 1 : (this.rng() < 0.5 ? -1 : 1));
                this.point(80, 'home');
            } else if (this.grace <= 0) {
                this.bursts.push({ x: nx, y: ROWS - 1, left: 360 });
                this.miss([`burst-${nx}-${ROWS - 1}`]);
                this.serve(-1);
                return;
            } else {
                this.puck.dy = -1;
            }
            return;
        }

        this.puck.x = nx;
        this.puck.y = ny;
    }

    lit() {
        const blink = this.grace > 0 && Math.floor(this.grace / 120) % 2 === 1;
        const ids = [
            'rink-top', 'rink-mid', 'rink-bot',
            ...Array.from({ length: this.walls }, (_, i) => `wallpip-${i}`),
            ...Array.from({ length: Math.max(0, this.lives - 1) }, (_, i) => `life-${i}`),
            `foe-${this.foeX}`,
            `puck-${this.puck.x}-${this.puck.y}`,
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
            ...(this.wallTime > 0 ? ['wall-0', 'wall-1'] : []),
        ];
        if (!blink && this.hold <= 0) {
            ids.push(`skater-${this.x}`);
            if (this.slapTime > 0) ids.push(`slap-${this.x}`);
        }
        return ids;
    }

    advise() {
        if (this.puck.dy > 0 && this.puck.y >= ROWS - 2 && Math.abs(this.puck.x - this.x) > 1 && this.walls > 0) {
            return { dx: 0, dy: 0, drop: true };
        }
        return { dx: Math.sign(this.puck.x - this.x), dy: 0, drop: false };
    }
}

const LANE_X = (x) => 72 + x * 56;
const ROW_Y = (y) => 78 + y * 58;

function places() {
    const all = {};
    all['rink-top'] = { colour: BLUE, d: 'M-196-3H196V3H-196Z', x: 240, y: 58 };
    all['rink-mid'] = { colour: BLUE, d: 'M-196-2H196V2H-196Z', x: 240, y: 194 };
    all['rink-bot'] = { colour: BLUE, d: 'M-196-3H196V3H-196Z', x: 240, y: 334 };
    for (let i = 0; i < 2; i++) {
        all[`wall-${i}`] = { colour: CYAN, d: 'M-196-5H196V5H-196Z', x: 240, y: 294 + i * 26 };
    }
    for (let x = 0; x < LANES; x++) {
        const px = LANE_X(x);
        all[`foe-${x}`] = { colour: RED, d: 'M-22-8H22V8H-22Z', x: px, y: ROW_Y(0) };
        all[`skater-${x}`] = { colour: CYAN, d: 'M-26-8H26V8H-26Z', x: px, y: ROW_Y(ROWS - 1) };
        all[`slap-${x}`] = { colour: GREEN, d: 'M-22-18H22V-8H-22Z', x: px, y: ROW_Y(ROWS - 1) };
        for (let y = 0; y < ROWS; y++) {
            const py = ROW_Y(y);
            all[`puck-${x}-${y}`] = { colour: AMBER, d: 'M-10 0A10 10 0 1 0 10 0A10 10 0 1 0-10 0Z', x: px, y: py };
            all[`burst-${x}-${y}`] = { colour: AMBER, d: 'M0-18L5-6 17-9 10 0 17 9 5 6 0 18-5 6-17 9-10 0-17-9-5-6Z', x: px, y: py };
        }
    }
    for (let i = 0; i < MAX_WALLS; i++) {
        all[`wallpip-${i}`] = { colour: CYAN, d: 'M-10-5H10V5H-10Z', x: 226 + i * 28, y: 24 };
    }
    for (let i = 0; i < 3; i++) {
        all[`life-${i}`] = { colour: CYAN, d: 'M-8-8H8V8H-8Z', x: 438 - i * 32, y: 24 };
    }
    Object.assign(all, digitPlaces(24, 8, 5, GREEN));
    return all;
}

class RinkRivalsDuel extends Machine {
    constructor(options) {
        super(options);
        this.points = [0, 0];
        this.held = new Set();
        this.resetRound(1);
    }

    resetRound(dy = 1) {
        this.pos = [3, 3];
        this.slap = [0, 0];
        this.puck = { x: 3, y: dy > 0 ? 1 : ROWS - 2, dx: this.rng() < 0.5 ? -1 : 1, dy };
        this.stepCd = 320;
        this.bursts = [];
        this.rest = 0;
        this.tie = false;
        this.timers = {};
    }

    get message() {
        const [a, b] = this.points;
        return 'Blue ' + a + ' / Gold ' + b + (this.over
            ? (a > b ? ' — Blue wins!' : ' — Gold wins!')
            : this.rest ? ' — Goal!' : ' — First to 3');
    }

    control(action, down) {
        if (!down) return this.held.delete(action);
        if (this.held.has(action) || this.over) return;
        this.held.add(action);
        if (this.rest) return;
        const i = Number(action.at(-1)) - 1;
        if (action.startsWith('fire')) {
            this.slap[i] = 180;
            this.sounds.push('shot');
        } else {
            this.move(i);
            this.timers['step' + i] = 0;
        }
    }

    move(i) {
        const dx = Number(this.held.has('right' + (i + 1))) - Number(this.held.has('left' + (i + 1)));
        this.pos[i] = Math.max(0, Math.min(LANES - 1, this.pos[i] + dx));
    }

    update(ms) {
        if (this.over) return;
        this.bursts = this.bursts.map((b) => ({ ...b, left: b.left - ms })).filter((b) => b.left > 0);
        if (this.rest) {
            this.rest -= ms;
            if (this.rest <= 0) this.resetRound(this.serveDir ?? 1);
            return;
        }
        for (const i of [0, 1]) {
            this.every('step' + i, 120, ms, () => this.move(i));
            this.slap[i] = Math.max(0, this.slap[i] - ms);
        }
        this.stepCd -= ms;
        if (this.stepCd > 0) return;
        this.stepCd = 320;
        let nx = this.puck.x + this.puck.dx;
        if (nx < 0 || nx >= LANES) { this.puck.dx *= -1; nx = this.puck.x + this.puck.dx; }
        const ny = this.puck.y + this.puck.dy;
        if (ny <= 0) {
            if (Math.abs(nx - this.pos[1]) <= 1) {
                this.puck = { x: nx, y: 1, dx: nx < this.pos[1] ? -1 : nx > this.pos[1] ? 1 : this.puck.dx, dy: 1 };
                this.sounds.push('point');
            } else {
                this.points[0]++;
                this.bursts.push({ x: nx, y: 0, left: 450 });
                this.serveDir = 1;
                this.rest = 800;
                this.over = this.points.includes(3);
                this.sounds.push(this.over ? 'over' : 'fanfare');
            }
            return;
        }
        if (ny >= ROWS - 1) {
            if (Math.abs(nx - this.pos[0]) <= 1) {
                this.puck = { x: nx, y: ROWS - 2, dx: nx < this.pos[0] ? -1 : nx > this.pos[0] ? 1 : this.puck.dx, dy: -1 };
                this.sounds.push('point');
            } else {
                this.points[1]++;
                this.bursts.push({ x: nx, y: ROWS - 1, left: 450 });
                this.serveDir = -1;
                this.rest = 800;
                this.over = this.points.includes(3);
                this.sounds.push(this.over ? 'over' : 'fanfare');
            }
            return;
        }
        this.puck.x = nx;
        this.puck.y = ny;
    }

    lit() {
        return [
            'rink-top', 'rink-mid', 'rink-bot',
            `skater-${this.pos[0]}`,
            `foe-${this.pos[1]}`,
            ...(this.slap[0] > 0 ? [`slap-${this.pos[0]}`] : []),
            `puck-${this.puck.x}-${this.puck.y}`,
            ...this.bursts.map((b) => `burst-${b.x}-${b.y}`),
        ];
    }
}

export default {
    id: 'rink-rivals',
    name: 'Rink Rivals',
    tagline: 'Guard the glowing blue crease, angle slap shots, and beat the red goalie.',
    like: { name: 'Donkey Kong Hockey', year: 1984 },
    how: [
        'Duel is for two players on one device. Blue uses the arrows and Space; Gold uses A, D and F. First to three goals wins.',
        'Use the joystick left and right to skate across your goal crease.',
        'Block the glowing amber puck and fire it back past the red rival at the top.',
        'Press Fire for a sharp slap shot bonus when the puck is close.',
        'Press Wall to raise a brief ice barrier across your crease. Two walls each period.',
        'Three lives, plus an extra at 1,000 points.',
    ],
    drops: ['Wall', 'blocks your goal crease briefly'],
    scores: 'Save 80. Slap return 110. Goal scored 220. Extra life at 1,000.',
    games: { a: 'Skill 1', b: 'Skill 2', duel: 'Duel' },
    digits: 5,
    number: (n) => number(n, 5),
    still: [
        'rink-top', 'rink-mid', 'rink-bot',
        'skater-2', 'foe-3', 'puck-4-2',
        'wallpip-0', 'wallpip-1', 'life-0', 'life-1',
    ],
    create: (options) => options.mode === 'duel' ? new RinkRivalsDuel(options) : new RinkRivals(options),
    places,
};
