// What every handheld game shares: the score, the three misses, the speed and the pause after a miss.
// No drawing and no browser here, so the games can be played by tests (tests/handhelds) in Node.
//
// A game moves in beats, like the old LCD handhelds: things jump from one printed place to the next and
// stay there until the next beat. A game says how long a beat is with beatMs() and what happens in beat().

/** How long to hold everything still after a miss, so the player sees what happened. */
export const MISS_HOLD = 1500;

/** Scores at which all misses are forgiven, unless a game says otherwise. */
export const FORGIVEN_AT = [200, 500];

export class Game {
    /** @param {{ mode?: 'a'|'b', rng?: () => number }} options mode b is the harder game. */
    constructor({ mode = 'a', rng = Math.random } = {}) {
        this.mode = mode;
        this.rng = rng;
        this.score = 0;
        this.misses = 0;
        this.over = false;
        /** Sounds to play since the last look; the console takes them out. */
        this.sounds = [];
        /** The segments to flash while the game holds still after a miss. */
        this.missed = [];
        this.hold = 0;
        /** How much is left of the lucky spell that some games give at 200 and 500 without a miss, in ms. */
        this.chance = 0;
        this.beats = 0;
        this.sinceBeat = 0;
    }

    get record() { return this.score; }

    /** Moves time on. Called for every frame drawn. */
    update(ms) {
        if (this.over) return;
        if (this.hold > 0) {
            this.hold -= ms;
            if (this.hold > 0) return;
            this.hold = 0;
            this.missed = [];
            if (this.misses >= 3) { this.over = true; this.sounds.push('over'); return; }
            this.restart();
            this.sinceBeat = 0;
            return;
        }
        this.chance = Math.max(0, this.chance - ms);
        this.passing(ms);
        this.sinceBeat += ms;
        const beat = this.beatMs();
        if (this.sinceBeat < beat) return;
        this.sinceBeat -= beat;
        this.beats++;
        this.beat();
    }

    /** A button. Presses while the game holds still after a miss are ignored. */
    press(button) {
        if (this.over || this.hold > 0) return;
        this.button(button);
    }

    get forgivenAt() { return FORGIVEN_AT; }

    /** What the speed follows: the score, or a share of it in a game that gives points by the ten. */
    get progress() { return this.score; }

    /** How long the lucky spell lasts, for a game that has one. What it does is up to the game, while `chance` is above 0. */
    get chanceMs() { return 0; }

    /** Timers that don't follow the beat. */
    passing() { }

    /** Clears the screen of whatever was moving, to carry on after a miss. */
    restart() { }

    /**
     * How long a beat lasts: `slow` ms at the start, never under `quick`. It speeds up with the score and
     * eases off a little after every hundred, as the originals did, so there is room to breathe.
     */
    pace(slow, quick) {
        const hundreds = Math.min(Math.floor(this.progress / 100), 9);
        const within = (this.progress % 100) / 100;
        return Math.max(quick, slow / (1 + 0.16 * hundreds + 0.3 * within + (this.mode === 'b' ? 0.18 : 0)));
    }

    /** How many things may be on the move at once: `few` at the start, `many` by about 300 points. */
    crowd(few, many) {
        return Math.min(many, few + Math.floor(this.progress / (300 / (many - few + 1))) + (this.mode === 'b' ? 1 : 0));
    }

    point(n = 1, sound = 'point') {
        const before = this.score;
        this.score += n;
        this.sounds.push(sound);
        if (!this.forgivenAt.some((at) => before < at && this.score >= at)) return;
        if (this.misses === 0 && this.chanceMs === 0) return;
        if (this.misses === 0) this.chance = this.chanceMs;
        this.misses = 0;
        this.sounds.push('forgiven');
    }

    /** @param {string[]} segments what to flash @param {number} cost a half miss costs 0.5 */
    miss(segments, cost = 1) {
        this.misses = Math.min(3, this.misses + cost);
        this.missed = segments;
        this.hold = MISS_HOLD;
        this.sounds.push('miss');
    }

    pick(list) { return list[Math.floor(this.rng() * list.length)]; }
}

/**
 * Whether new deadlines leave time to reach them all. Each is { at, place }, `at` in beats. Two different
 * places must be at least `apart` beats from each other; the same place may be needed again after one.
 */
export function reachable(existing, wanted, apart) {
    return wanted.every((w) => existing.every((e) => Math.abs(e.at - w.at) >= (e.place === w.place ? 1 : apart)));
}

/**
 * Looks ahead for a way to get everything done with one move a beat, and returns the first move, or undefined
 * if there is none. `step(state, move)` gives the state a beat later, or null if that would be a miss.
 */
export function wayThrough(state, { moves, step, done, limit = 24 }) {
    let edge = [{ state, first: undefined }];
    const seen = new Set([JSON.stringify(state)]);
    for (let beat = 0; beat < limit && edge.length; beat++) {
        const next = [];
        for (const { state: from, first } of edge) {
            for (const move of moves) {
                const to = step(from, move);
                if (!to) continue;
                const way = first === undefined ? move : first;
                if (done(to)) return way;
                const key = JSON.stringify(to);
                if (seen.has(key)) continue;
                seen.add(key);
                next.push({ state: to, first: way });
            }
        }
        edge = next;
    }
    return undefined;
}

/**
 * Whether someone making one move a beat can keep clear until a time, `end`, when the danger is over. The state holds
 * the time as `t`, and `step(state, move)` gives the state a beat later, or null if that would be a miss.
 */
export function keepsClear({ moves, step, end }) {
    const known = new Map();
    const safe = (state) => {
        if (state.t >= end) return true;
        const key = JSON.stringify(state);
        if (!known.has(key)) {
            known.set(key, moves.some((move) => {
                const to = step(state, move);
                return to !== null && safe(to);
            }));
        }
        return known.get(key);
    };
    return safe;
}
