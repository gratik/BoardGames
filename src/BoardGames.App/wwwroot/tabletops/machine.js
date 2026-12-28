import { Game } from '../handhelds/rules.js';

const LIVES = 3;
const EXTRA_AT = 1000;

/**
 * What the tabletop games share: the joystick, Fire held down, timers of their own beside the beat, and an extra
 * life at 1,000. A game answers the joystick in steer().
 */
export class Machine extends Game {
    constructor(options) {
        super(options);
        this.stick = { dx: 0, dy: 0 };
        this.firing = false;
        this.extra = false;
        this.timers = {};
    }

    get lives() { return LIVES + (this.extra ? 1 : 0) - this.misses; }

    // The base class ends a game at three misses; an extra life moves that on.
    miss(places) {
        super.miss(places);
        if (this.extra && !this.spent && this.misses >= 3) { this.spent = true; this.extra = false; this.misses = 2; }
    }

    point(n, sound = 'point') {
        const before = this.score;
        this.score += n;
        this.sounds.push(sound);
        if (before < EXTRA_AT && this.score >= EXTRA_AT) { this.extra = true; this.sounds.push('forgiven'); }
    }

    every(name, period, ms, act) {
        this.timers[name] = (this.timers[name] ?? 0) + ms;
        while (this.timers[name] >= period && this.hold <= 0) {
            this.timers[name] -= period;
            act();
        }
    }

    /** The joystick, as it is held: each of dx and dy is -1, 0 or 1. */
    lean(dx, dy) {
        if (dx === this.stick.dx && dy === this.stick.dy) return;
        this.stick = { dx, dy };
        this.timers.steer = 0;
        if (this.over || this.hold > 0) return;
        if (dx || dy) this.steer(); // answers at once, then again while held
    }
}
