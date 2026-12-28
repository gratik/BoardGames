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
