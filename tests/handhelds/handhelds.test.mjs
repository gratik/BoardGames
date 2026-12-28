// The handheld games' rules, run in Node with no browser: node --test tests/handhelds/*.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { Game, reachable, wayThrough } from '../../src/BoardGames.App/wwwroot/handhelds/rules.js';
import { GAMES } from '../../src/BoardGames.App/wwwroot/handhelds/games.js';

/** A repeatable random number generator, so a failure can be looked into. */
function seeded(seed) {
    return () => {
        seed = (seed + 0x6D2B79F5) | 0;
        let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
        t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
}

const CORNERS = ['ul', 'll', 'ur', 'lr'];
const BUTTONS = { sides: ['left', 'right', 'left', 'right'], corners: CORNERS, lifts: CORNERS, rows: CORNERS };

/** Plays with the game's own advice, a press every `gap` ms at most, up to `target` points. */
function play(handheld, mode, seed, gap, target, look = () => { }, choose = (advice) => advice) {
    const game = handheld.create({ mode, rng: seeded(seed) });
    let since = 0;
    for (let ms = 0; ms < 3_600_000 && !game.over && game.score < target; ms += 10) {
        game.update(10);
        since += 10;
        if (since >= gap) {
            const button = choose(game.advise());
            if (button) { game.press(button); since = 0; }
        }
        look(game);
    }
    return game;
}

for (const handheld of GAMES) {
    for (const mode of ['a', 'b']) {
        test(`${handheld.name}, Game ${mode.toUpperCase()}: a quick player never has to miss`, () => {
            for (let seed = 1; seed <= 8; seed++) {
                let misses = 0;
                const game = play(handheld, mode, seed, 120, 1200, (g) => { misses = Math.max(misses, g.misses); });
                assert.equal(misses, 0, `seed ${seed} missed at ${game.score}`);
                assert.ok(game.score >= 1200, `seed ${seed} stopped at ${game.score}`);
            }
        });

        test(`${handheld.name}, Game ${mode.toUpperCase()}: doing nothing ends the game after three misses`, () => {
            const game = handheld.create({ mode, rng: seeded(3) });
            for (let ms = 0; ms < 120_000 && !game.over; ms += 10) game.update(10);
            assert.ok(game.over);
            assert.equal(game.misses, 3);
            game.press('left'); // too late: nothing to break
        });

        test(`${handheld.name}, Game ${mode.toUpperCase()}: every segment it lights is drawn`, () => {
            const { segments } = handheld.art();
            const lit = new Set();
            play(handheld, mode, 5, 500, 400, (g) => { for (const id of [...g.lit(), ...g.missed]) lit.add(id); });
            assert.deepEqual([...lit].filter((id) => !(id in segments)), []);
        });
    }

    test(`${handheld.name}: nothing is drawn that never shows`, () => {
        const unseen = new Set(Object.keys(handheld.art().segments));
        for (let seed = 1; seed <= 60 && unseen.size > 0; seed++) {
            const chance = seeded(seed * 7919);
            const careless = (advice) => (chance() < 0.7 ? advice : BUTTONS[handheld.pad ?? 'sides'][Math.floor(chance() * 4)]);
            play(handheld, seed % 2 ? 'a' : 'b', seed, 150 * (1 + seed % 4), 300,
                (g) => { for (const id of [...g.lit(), ...g.missed]) unseen.delete(id); }, careless);
        }
        assert.deepEqual([...unseen], []);
    });
}

test('misses are forgiven at 200 and 500, and not in between', () => {
    const game = new Game();
    game.misses = 2;
    game.score = 198;
    game.point();
    assert.equal(game.misses, 2);
    game.point(3); // past 200 without stopping on it
    assert.equal(game.misses, 0);
    game.misses = 1;
    game.score = 300;
    game.point();
    assert.equal(game.misses, 1);
    game.score = 499;
    game.point();
    assert.equal(game.misses, 0);
});

test('the pace quickens, eases off after each hundred, and never passes its limit', () => {
    const game = new Game();
    const at = (score) => { game.score = score; return game.pace(400, 150); };
    assert.equal(at(0), 400);
    assert.ok(at(99) < at(50) && at(100) > at(99) && at(100) < at(0));
    assert.ok(at(5000) >= 150);
});

test('reachable wants room between different places only', () => {
    const coming = [{ at: 5, place: 1 }];
    assert.ok(!reachable(coming, [{ at: 6, place: 2 }], 2));
    assert.ok(reachable(coming, [{ at: 7, place: 2 }], 2));
    assert.ok(reachable(coming, [{ at: 6, place: 1 }], 2));
    assert.ok(!reachable(coming, [{ at: 5, place: 1 }], 2));
});

test('wayThrough finds the first move of a way to the end, or says there is none', () => {
    const walk = (goal, wall) => ({ moves: [0, -1, 1], step: (at, move) => (at + move === wall ? null : at + move), done: (at) => at === goal, limit: 6 });
    assert.equal(wayThrough(0, walk(3)), 1);
    assert.equal(wayThrough(0, walk(-2)), -1);
    assert.equal(wayThrough(0, walk(3, 2)), undefined);
});
