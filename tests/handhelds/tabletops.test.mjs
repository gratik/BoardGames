// The tabletop games' rules, run in Node with no browser: node --test tests/handhelds/*.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/tabletops/games.js';

/** A repeatable random number generator, so a failure can be looked into. */
function seeded(seed) {
    return () => {
        seed = (seed + 0x6D2B79F5) | 0;
        let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
        t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
}

/** Plays with the game's own advice, looking up every `gap` ms and firing all the while. */
function play(machine, mode, seed, gap, minutes, look = () => { }) {
    const game = machine.create({ mode, rng: seeded(seed) });
    game.firing = true;
    for (let ms = 0; ms < minutes * 60_000 && !game.over; ms += 16) {
        game.update(16);
        if (ms % gap < 16) {
            const { dx, dy, drop } = game.advise();
            game.lean(dx, dy);
            game.lean(0, 0);
            if (drop) game.press('drop');
        }
        look(game);
    }
    return game;
}

test('Circuit Trace: parking inside or retracing one wire cannot farm points', () => {
    const machine = GAMES.find(m => m.id === 'circuit-trace');
    for (const mode of ['a', 'b']) {
        const game = machine.create({ mode, rng: seeded(3) });
        game.lean(0, -1);
        game.lean(0, 0);
        assert.equal(game.score, 100);
        for (let i = 0; i < 140; i++) game.update(100);
        assert.equal(game.score, 100);
        assert.equal(game.misses, 0);
        game.lean(1, 0);
        game.lean(0, 0);
        for (let i = 0; i < 140; i++) game.update(100);
        assert.equal(game.misses, 0);
        game.lean(-1, 0);
        game.lean(0, 0);
        for (let i = 0; i < 10; i++) game.update(100);
        assert.equal(game.misses, 1);
        assert.equal(game.score, 200);
    }
});

test('Circuit Trace: a diagonal input only claims a drawn wire', () => {
    const machine = GAMES.find(m => m.id === 'circuit-trace');
    const game = machine.create({ mode: 'a' });
    game.lean(1, -1);
    assert.equal(game.claimed.size, 1);
    const [wire] = game.claimed;
    assert.ok(machine.places()[wire]);
});

test('Circuit Trace: advice can finish every square and refresh the timer', () => {
    const game = GAMES.find(m => m.id === 'circuit-trace').create({ mode: 'a', rng: seeded(3) });
    game.enemies = [];
    for (let i = 0; i < 100 && game.boxes.size < 16; i++) {
        const { dx, dy } = game.advise();
        game.lean(dx, dy);
        game.lean(0, 0);
    }
    assert.equal(game.boxes.size, 16);
    game.beat();
    assert.equal(game.round, 1);
    assert.equal(game.claimed.size, 0);
    assert.ok(game.lit().includes('time-14'));
});

for (const machine of GAMES) {
    for (const mode of ['a', 'b']) {
        test(`${machine.name}, ${machine.games[mode]}: a quick player gets well past the first dive`, () => {
            const scores = Array.from({ length: 9 }, (_, i) => play(machine, mode, i + 1, 48, 10).score).sort((a, b) => a - b);
            assert.ok(scores[4] >= 2000, `scores ${scores}`);
        });

        test(`${machine.name}, ${machine.games[mode]}: doing nothing ends the game`, () => {
            const game = machine.create({ mode, rng: seeded(3) });
            for (let ms = 0; ms < 300_000 && !game.over; ms += 16) game.update(16);
            assert.ok(game.over);
            game.press('fire'); // too late: nothing to break
        });
    }

    test(`${machine.name}: everything it lights is drawn`, () => {
        const places = machine.places();
        // The glow renderer fills paths, so a horizontal or vertical line alone is invisible.
        for (const [id, place] of Object.entries(places)) {
            assert.doesNotMatch(place.d, /^M[-\d. ]+[HV][-\d.]+Z?$/i, id);
        }
        const lit = new Set([...machine.still, ...machine.number(12345)]);
        for (let seed = 1; seed <= 4; seed++) play(machine, 'b', seed, 48, 5, (g) => { for (const id of [...g.lit(), ...g.missed]) lit.add(id); });
        assert.deepEqual([...lit].filter((id) => !(id in places)), []);
    });
}

const deep = GAMES.find((g) => g.id === 'lantern-deep');

test('Lantern Deep: there is always a way through the rock', () => {
    for (let seed = 1; seed <= 20; seed++) {
        const game = deep.create({ mode: 'b', rng: seeded(seed) });
        let open = [0, 1, 2, 3, 4, 5]; // the rows a submarine could be in, one step up or down for each column
        for (let column = 0; column < 400; column++) {
            game.stage = Math.floor(column / 40) % 4;
            const { floor, roof } = game.next();
            game.things = [];
            game.sea.shift();
            game.sea.push({ floor, roof });
            assert.ok(7 - floor - roof >= 3, `seed ${seed}, column ${column}: floor ${floor}, roof ${roof}`);
            open = [0, 1, 2, 3, 4, 5, 6].filter((r) => r >= roof && r < 7 - floor && open.some((o) => Math.abs(o - r) <= 1));
            assert.ok(open.length > 0, `seed ${seed}, column ${column}: shut`);
        }
    }
});

/** A submarine alone in still water. */
function calm() {
    const game = deep.create({ rng: () => 0.99 });
    game.grace = 0;
    game.beatMs = () => 1e9;
    return game;
}

test('Lantern Deep: a bubble is a breath of air, and torpedoes pass through it', () => {
    const game = calm();
    game.air = 10;
    game.things = [{ kind: 'bubble', c: 2, r: 2 }];
    game.press('fire');
    game.update(16);
    assert.equal(game.things.length, 1);
    game.lean(1, 0);
    assert.equal(game.things.length, 0);
    assert.equal(game.air, 22);
    assert.equal(game.score, 10);
});

test('Lantern Deep: only a charge from above opens the clam', () => {
    const game = calm();
    game.stage = 3;
    game.sub = { c: 1, r: 5 };
    game.things = [{ kind: 'clam', c: 3, r: 5 }];
    game.press('fire');
    for (let i = 0; i < 20; i++) game.update(16);
    assert.equal(game.things.length, 1);
    game.sub = { c: 3, r: 3 };
    game.press('drop');
    for (let i = 0; i < 20; i++) game.update(16);
    assert.equal(game.dives, 1);
    assert.equal(game.score, 100);
    assert.equal(game.stage, 0);
});

test('Lantern Deep: the dark hides rock beyond the lantern until a torpedo passes', () => {
    const game = calm();
    game.stage = 2;
    assert.ok(game.lit().includes('rock-4-6'));
    assert.ok(!game.lit().includes('rock-7-6'));
    game.shots = [{ c: 7, r: 2 }];
    assert.ok(game.lit().includes('rock-7-6'));
});

test('Lantern Deep: an extra submarine at 1,000 gives four lives in all', () => {
    const game = calm();
    game.point(1000);
    assert.equal(game.lives, 4);
    for (let left = 3; left >= 0; left--) {
        assert.ok(!game.over);
        game.lose();
        assert.equal(game.lives, left);
        game.update(2000);
    }
    assert.ok(game.over);
});

const watch = GAMES.find((g) => g.id === 'frost-watch');

/** A fox alone under a clear, still sky. */
function still() {
    const game = watch.create({ rng: () => 0.99 });
    game.grace = 0;
    game.beatMs = () => 1e9;
    return game;
}

test('Frost Watch: every wisp comes down on a chimney by neighbouring steps', () => {
    const game = watch.create({ rng: seeded(11) });
    for (let n = 0; n < 500; n++) {
        const path = game.way();
        const end = path[path.length - 1];
        assert.ok(end.r === 6 && end.c >= 0 && end.c < 9);
        path.slice(1).forEach((p, i) => assert.ok(Math.abs(p.c - path[i].c) <= 1 && Math.abs(p.r - path[i].r) <= 1 && p.r >= 0, JSON.stringify(path)));
    }
});

test('Frost Watch: standing over a frozen chimney thaws it, and a fourth one frozen costs a life', () => {
    const game = still();
    game.ice = new Set([4, 7]);
    for (let ms = 0; ms < 1000; ms += 16) game.update(16);
    assert.deepEqual([...game.ice], [7]);
    assert.equal(game.score, 5);
    game.ice = new Set([0, 1, 7]);
    game.wisps = [{ path: [{ c: 8, r: 5 }, { c: 8, r: 6 }], i: 0 }];
    game.beat();
    assert.equal(game.misses, 1);
    assert.equal(game.missed.length, 4);
});

test('Frost Watch: a flare melts the lower sky only, and there are two', () => {
    const game = still();
    const at = (r) => ({ path: [{ c: 2, r }], i: 0 });
    game.wisps = [at(1), at(4), at(5)];
    game.press('drop');
    assert.equal(game.wisps.length, 1);
    assert.equal(game.score, 10);
    game.flare = 0;
    game.press('drop');
    game.flare = 0;
    game.press('drop');
    assert.equal(game.flares, 0);
});

test('Frost Watch: the cloud minds a spark only in its open eye, and dawn follows the fourth', () => {
    const game = still();
    game.watch = 2;
    game.cloud = { c: 4, way: 1, hits: 0, open: false };
    game.sting({ c: 4, r: 1 });
    game.cloud.open = true;
    game.sting({ c: 3, r: 1 });
    assert.equal(game.cloud.hits, 0);
    for (let i = 0; i < 4; i++) game.sting({ c: 4, r: 1 });
    assert.equal(game.nights, 1);
    assert.equal(game.score, 40 + 50 + 45);
});

test('Rivet Run jumps once per press, lands on barrels and lets them descend ladders', () => {
    const game = GAMES.find(m => m.id === 'rivet-run').create({ rng: () => 0 });
    game.grace = 0;
    game.barrels = [{ c: 4, r: 6, dir: 1 }, { c: 7, r: 2, dir: 1 }];
    game.lean(0, -1);
    assert.ok(game.lit().includes('climber-4-5'));
    game.passing(400);
    assert.equal(game.misses, 0);
    game.passing(20);
    assert.equal(game.misses, 1);
    game.moveBarrels();
    assert.equal(game.barrels[1].r, 4);
});

test('Sentinel Drift scrolls in both directions and only delivers at a world edge', () => {
    const game = GAMES.find(m => m.id === 'sentinel-drift').create({});
    game.lean(0, 1);
    game.steer();
    assert.ok(game.carry);
    game.lean(0, -1);
    game.steer();
    game.steer();
    game.lean(1, 0);
    for (let i = 0; i < 4; i++) game.steer();
    assert.ok(game.carry);
    assert.ok(!game.lit().includes('east'));
    for (let i = 0; i < 10; i++) game.steer();
    assert.ok(game.lit().includes('east'));
    assert.equal(game.carry, null);
    assert.ok(game.lit().includes('civilian-8-6'));
    game.lean(-1, 0);
    for (let i = 0; i < 19; i++) game.steer();
    assert.ok(game.lit().includes('west'));
    assert.ok(game.lit().includes('civilian-2-6'));
});

test('High Noon Lane settles simultaneous hits together and ends on the third point', () => {
    const game = GAMES.find(m => m.id === 'high-noon-lane').create({ mode: 'duel' });
    const tap = key => { game.control(key, true); game.control(key, false); };
    for (let i = 0; i < 4; i++) {
        for (let j = 0; j < 6; j++) tap('left2');
        tap('fire1');
        if (!i) tap('fire2');
        game.update(360);
        assert.deepEqual(game.points, [i, 0]);
        assert.equal(game.over, i === 3);
        game.update(800);
    }
});

test('High Noon Lane lets Gold dodge and hit Blue while both fire', () => {
    const game = GAMES.find(m => m.id === 'high-noon-lane').create({ mode: 'duel' });
    game.control('left2', true);
    game.update(700);
    game.control('left2', false);
    game.control('fire1', true);
    game.control('fire2', true);
    game.control('right2', true);
    game.update(360);
    assert.deepEqual(game.points, [0, 1]);
});

test('Sky Raid pulse scores mines and aircraft without removing towers', () => {
    const game = GAMES.find(m => m.id === 'sky-raid').create({});
    const { c, r } = game.ship;
    game.mines = [{ c, r, kind: 'mine' }];
    game.enemies = [{ c, r, kind: 'ace' }, { c: c + 1, r, kind: 'drone' }];
    game.structures = [{ c, top: r, bottom: r + 1 }];
    game.press('drop');
    assert.equal(game.score, 50 + 70 + 50);
    assert.equal(game.mines.length + game.enemies.length, 0);
    assert.equal(game.structures.length, 1);
});

test('Munch Vault wraps through the middle tunnel, flips chasers on berries, and freezes on pulse', () => {
    const game = GAMES.find(m => m.id === 'munch-vault').create({ mode: 'a', rng: seeded(2) });
    // Warp left from (0,2) to (6,2)
    game.player = { x: 0, y: 2 };
    game.lean(-1, 0);
    game.lean(0, 0);
    assert.deepEqual(game.player, { x: 6, y: 2 });

    // Eat berry at (6,0) via stepping up from (6,1), then eat a chaser
    game.player = { x: 6, y: 1 };
    game.lean(0, -1);
    game.lean(0, 0);
    assert.ok(game.power > 0);
    const before = game.score;
    game.chasers = [{ x: 5, y: 0, wait: 0 }];
    game.lean(-1, 0);
    game.lean(0, 0);
    assert.equal(game.score - before, 300); // 50 pellet + 250 chaser
    assert.equal(game.chasers[0].wait, 4);

    // Pulse freezes chasers and spends one charge
    game.power = 0;
    game.chasers = [{ x: 2, y: 2, wait: 0 }];
    game.press('drop');
    assert.equal(game.pulses, 1);
    assert.ok(game.freeze > 0);
    game.beat();
    assert.deepEqual({ x: game.chasers[0].x, y: game.chasers[0].y }, { x: 2, y: 2 });
});

test('Redline Run refills fuel from green cells and rams traffic under shield', () => {
    const game = GAMES.find(m => m.id === 'redline-run').create({ mode: 'a', rng: seeded(5) });
    game.fuel = 4;
    game.fuelCells = [{ lane: 3, row: 5 }];
    game.lean(1, 0);
    game.lean(0, 0);
    assert.equal(game.fuel, 10);
    assert.equal(game.score, 100);

    game.press('drop');
    assert.equal(game.shields, 1);
    game.cars = [{ lane: 3, row: 5, kind: 'car' }];
    game.checkCollide();
    assert.equal(game.cars.length, 0);
    assert.equal(game.score, 180);
});

test('Egg Guard bonks adjacent dinosaurs and clears the screen on flare', () => {
    const game = GAMES.find(m => m.id === 'egg-guard').create({ mode: 'a', rng: seeded(3) });
    game.dinos = [{ x: 2, y: 2, kind: 'dino' }, { x: 0, y: 0, kind: 'bird' }];
    game.press('fire');
    assert.equal(game.score, 120);
    assert.equal(game.dinos.length, 1);

    game.press('drop');
    assert.equal(game.flares, 1);
    assert.equal(game.dinos.length, 0);
    assert.equal(game.score, 200);
});

test('Grid Trio cycles through light trails, tanks, and rotating core', () => {
    const game = GAMES.find(m => m.id === 'grid-trio').create({ mode: 'a', rng: seeded(2) });
    assert.equal(game.stage, 0);
    game.stageTicks = 11;
    game.beat();
    assert.equal(game.stage, 1);
    game.kills = 3;
    game.tanks = [{ x: 2, y: 1, dx: 1 }];
    game.shots = [{ x: 2, y: 2 }];
    game.moveShots();
    assert.equal(game.stage, 2);
    game.coreHp = 1;
    game.shots = [{ x: 3, y: 1 }];
    game.shieldGap = 3;
    game.moveShots();
    assert.equal(game.stage, 0);
    assert.equal(game.round, 1);
});

test('Treble Trouble swats falling notes and sweeps the staff with Chord', () => {
    const game = GAMES.find(m => m.id === 'treble-trouble').create({ mode: 'a', rng: seeded(4) });
    game.notes = [{ x: 2, y: 3, kind: 'note' }, { x: 5, y: 2, kind: 'sharp' }];
    game.press('fire');
    assert.equal(game.score, 90);
    assert.equal(game.notes.length, 1);
    game.press('drop');
    assert.equal(game.chords, 1);
    assert.equal(game.notes.length, 0);
    assert.equal(game.score, 170);
});

test('Quay Bout scores double on windup counters and knocks out the brute', () => {
    const game = GAMES.find(m => m.id === 'quay-bout').create({ mode: 'a', rng: seeded(6) });
    game.bruteX = 2;
    game.bruteHp = 2;
    game.wind = true;
    game.press('fire');
    assert.equal(game.round, 1);
    assert.equal(game.score, 660); // 200 counter + 460 KO bonus
    game.press('drop');
    assert.ok(game.flurryTime > 0);
});

test('Fuse Sprint delivers crates across the boardwalk and clears sparks with Douse', () => {
    const game = GAMES.find(m => m.id === 'fuse-sprint').create({ mode: 'a', rng: seeded(2) });
    game.x = 5;
    game.lean(1, 0);
    game.lean(0, 0);
    assert.equal(game.carrying, false);
    assert.equal(game.score, 180);
    game.sparks = [{ x: 2, y: 1 }, { x: 4, y: 2 }];
    game.press('drop');
    assert.equal(game.douses, 1);
    assert.equal(game.sparks.length, 0);
    assert.equal(game.score, 300);
});

test('Juggle Ring catches fruit and clears red torches with Spin', () => {
    const game = GAMES.find(m => m.id === 'juggle-ring').create({ mode: 'a', rng: seeded(3) });
    game.items = [{ x: 3, y: 3, kind: 'fruit' }, { x: 1, y: 2, kind: 'torch' }];
    game.press('fire');
    assert.equal(game.score, 130);
    game.press('drop');
    assert.equal(game.spins, 1);
    assert.equal(game.items.length, 0);
    assert.equal(game.score, 200);
});

test('Barrel Top stomps nearby fireballs and clears the tent with Roar', () => {
    const game = GAMES.find(m => m.id === 'barrel-top').create({ mode: 'a', rng: seeded(4) });
    game.embers = [{ x: 3, y: 3 }, { x: 0, y: 1 }];
    game.press('fire');
    assert.equal(game.score, 90);
    assert.equal(game.embers.length, 1);
    game.press('drop');
    assert.equal(game.roars, 1);
    assert.equal(game.embers.length, 0);
    assert.equal(game.score, 170);
});

test('Corner Clash counters windups and raises Guard shield', () => {
    const game = GAMES.find(m => m.id === 'corner-clash').create({ mode: 'a', rng: seeded(5) });
    game.foeX = 2;
    game.foeWind = true;
    game.press('fire');
    assert.equal(game.score, 210);
    game.press('drop');
    assert.equal(game.guards, 1);
    assert.ok(game.guardTime > 0);
});

test('Mist Match sprays bees and clears the canopy with Fan', () => {
    const game = GAMES.find(m => m.id === 'mist-match').create({ mode: 'a', rng: seeded(6) });
    game.bees = [{ x: 2, y: 2 }, { x: 5, y: 1 }];
    game.mists = [{ x: 2, y: 3 }];
    game.moveMist();
    assert.equal(game.score, 100);
    game.press('drop');
    assert.equal(game.fans, 1);
    assert.equal(game.bees.length, 0);
    assert.equal(game.score, 180);
});

test('Rink Rivals scores goals past the rival and raises a crease Wall', () => {
    const game = GAMES.find(m => m.id === 'rink-rivals').create({ mode: 'a', rng: seeded(7) });
    game.foeX = 0;
    game.puck = { x: 5, y: 1, dx: 1, dy: -1 };
    game.beat();
    assert.equal(game.goals, 1);
    assert.equal(game.score, 220);
    game.press('drop');
    assert.equal(game.walls, 1);
    assert.ok(game.wallTime > 0);
});

test('Pipe Leap collects coins on jump and smashes hazards under Dash', () => {
    const game = GAMES.find(m => m.id === 'pipe-leap').create({ mode: 'a', rng: seeded(8) });
    game.coins = [{ x: 1, y: 2 }];
    game.press('fire');
    assert.equal(game.y, 2);
    assert.equal(game.score, 90);
    game.y = 3;
    game.hazards = [{ x: 1, y: 3, kind: 'pipe' }];
    game.press('drop');
    game.checkCollide();
    assert.equal(game.hazards.length, 0);
    assert.equal(game.score, 190);
});

test('Corner Clash duel awards simultaneous draw and single hits up to 3', () => {
    const game = GAMES.find(m => m.id === 'corner-clash').create({ mode: 'duel' });
    const tap = (k) => { game.control(k, true); game.control(k, false); };
    tap('right1'); tap('right1'); // Blue to lane 3 (Gold at 3)
    tap('fire1'); tap('fire2');
    game.update(16);
    assert.equal(game.tie, true);
    assert.deepEqual(game.points, [0, 0]);
    game.update(800);
    tap('right1'); tap('right1');
    tap('fire1');
    game.update(16);
    assert.deepEqual(game.points, [1, 0]);
});

test('Mist Match duel resolves simultaneous shots as a draw and scores direct hits', () => {
    const game = GAMES.find(m => m.id === 'mist-match').create({ mode: 'duel' });
    const tap = (k) => { game.control(k, true); game.control(k, false); };
    tap('right1'); tap('right1'); // Blue to lane 4 (Gold at 4)
    tap('fire1'); tap('fire2');
    game.update(360);
    assert.equal(game.tie, true);
    assert.deepEqual(game.points, [0, 0]);
    game.update(800);
    tap('right1'); tap('right1');
    tap('fire1');
    game.update(360);
    assert.deepEqual(game.points, [1, 0]);
});

test('Rink Rivals duel scores goals when a player misses the crease and ends at 3', () => {
    const game = GAMES.find(m => m.id === 'rink-rivals').create({ mode: 'duel', rng: seeded(2) });
    game.pos[1] = 0;
    game.puck = { x: 5, y: 1, dx: 1, dy: -1 };
    game.update(320);
    assert.deepEqual(game.points, [1, 0]);
    assert.ok(game.lit().includes('burst-6-0'));
});
