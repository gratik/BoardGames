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

for (const handheld of GAMES.filter((g) => !g.luck)) {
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
        const look = (g) => { for (const id of [...g.lit(), ...g.missed]) unseen.delete(id); };
        play(handheld, 'a', 1, 500, 1, look, () => null); // some things only happen to a player who does nothing
        for (let seed = 1; seed <= 60 && unseen.size > 0; seed++) {
            const chance = seeded(seed * 7919);
            const careless = (advice) => (chance() < 0.7 ? advice : BUTTONS[handheld.pad ?? 'sides'][Math.floor(chance() * 4)]);
            play(handheld, seed % 2 ? 'a' : 'b', seed, 150 * (1 + seed % 4), 300,
                look, careless);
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

const named = (id, mode = 'a', seed = 1) => GAMES.find((g) => g.id === id).create({ mode, rng: seeded(seed) });

test('Dandelion Drop: rowing up in the middle of the last beat is soon enough, a beat later is not', () => {
    for (const [late, score, misses] of [[false, 1, 0], [true, 0, 1]]) {
        const game = named('dandelion-drop');
        game.mice = [{ lane: 1, step: 5, snag: 0, caught: false }];
        game.shell = 0;
        game.beat();
        assert.equal(game.score, 0);
        if (late) game.beat();
        game.press('right');
        assert.deepEqual([game.score, game.misses], [score, misses]);
    }
});

test('Dandelion Drop: the willow catches mice in Game B only, and lets every one go again', () => {
    for (const mode of ['a', 'b']) {
        let caught = 0, longest = 0, hanging = 0, beats = 0;
        for (let seed = 1; seed <= 20; seed++) {
            play(GAMES.find((g) => g.id === 'dandelion-drop'), mode, seed, 120, 400, (g) => {
                if (g.beats === beats) return;
                beats = g.beats;
                const snagged = g.mice.filter((m) => m.snag);
                assert.ok(snagged.length <= 1);
                if (snagged.length && !hanging) caught++;
                hanging = snagged.length ? hanging + 1 : 0;
                longest = Math.max(longest, hanging);
            });
        }
        if (mode === 'a') assert.equal(caught, 0);
        else assert.ok(caught > 50 && longest >= 4 && longest <= 40, `${caught} caught, ${longest} beats at most`);
    }
});

test('Short Order: the pan stops at the last thing', () => {
    for (const [mode, last] of [['a', 2], ['b', 3]]) {
        const game = named('short-order', mode);
        for (let i = 0; i < 6; i++) game.press('right');
        assert.equal(game.pan, last);
        for (let i = 0; i < 6; i++) game.press('left');
        assert.equal(game.pan, 0);
    }
});

test('Short Order: a pan already in place flips what comes down, once', () => {
    const game = named('short-order');
    game.things = [{ column: 1, height: 1, peak: 3, way: -1, held: 0, caught: false }];
    game.beat();
    game.press('left');
    game.press('right');
    assert.equal(game.score, 1);
    game.beat();
    assert.deepEqual([game.things[0].height, game.things[0].way, game.misses], [1, 1, 0]);
});

test('Short Order: the heron holds the egg now and then, and always lets go', () => {
    let held = 0, longest = 0, now = 0, beats = 0;
    for (let seed = 1; seed <= 20; seed++) {
        play(GAMES.find((g) => g.id === 'short-order'), seed % 2 ? 'a' : 'b', seed, 120, 400, (g) => {
            if (g.beats === beats) return;
            beats = g.beats;
            assert.ok(g.things.every((t) => !t.held || (t.column === 0 && t.height === 4)));
            const holding = g.things[0].held > 0;
            if (holding && !now) held++;
            now = holding ? now + 1 : 0;
            longest = Math.max(longest, now);
        });
    }
    assert.ok(held > 50 && longest >= 3 && longest <= 40, `${held} held, ${longest} beats at most`);
});

test('after a miss nothing comes down in the first two beats', () => {
    for (const id of ['dandelion-drop', 'short-order']) {
        for (const mode of ['a', 'b']) {
            const game = named(id, mode);
            game.restart();
            game.shell = game.pan = -1; // nowhere, so nothing is caught
            game.beat();
            game.beat();
            assert.deepEqual([game.misses, game.score], [0, 0]);
            assert.ok(!(game.things ?? []).some((t) => t.height === 0) && !(game.mice ?? []).some((m) => game.down(m)));
        }
    }
});

test('Hippo Post: a gulping hippo still carries you, one under the water does not', () => {
    for (const [at, misses] of [[3, 0], [4, 1]]) {
        const game = named('hippo-post');
        game.hippos[1].at = at;
        game.press('right');
        assert.equal(game.misses, misses);
    }
});

test('Hippo Post: 8 points each way, and nothing for going to and fro', () => {
    const game = named('hippo-post');
    for (const b of ['right', 'left', 'right', 'right', 'left', 'right']) game.press(b);
    assert.equal(game.score, 2);
    for (let i = 0; i < 4; i++) game.press('right');
    assert.equal(game.score, 8);
    assert.ok(game.lit().includes('letters-6'));
    for (let i = 0; i < 6; i++) game.press('left');
    assert.equal(game.score, 16);
});

test('Hippo Post: a hippo ducks only when there was somewhere to step to', () => {
    const duck = (left, right, here) => {
        const game = named('hippo-post');
        game.place = 2;
        game.here = here;
        [game.hippos[1].at, game.hippos[2].at, game.hippos[3].at] = [left, 3, right];
        game.beat();
        return game.misses;
    };
    assert.equal(duck(-1, 4, 1000), 1);
    assert.equal(duck(-1, 4, 100), 0); // only just stepped on
    assert.equal(duck(3, 4, 1000), 0); // nowhere to go
});

test('Hippo Post: in Game A the middle hippo keeps still for a player who keeps moving', () => {
    for (const mode of ['a', 'b']) {
        let ducked = false;
        for (let seed = 1; seed <= 20; seed++) {
            play(GAMES.find((g) => g.id === 'hippo-post'), mode, seed, 120, 300, (g) => { ducked ||= g.hippos[3].at === 4; });
        }
        assert.equal(ducked, mode === 'b');
    }
});

test('Flea Circus: a cushion in place bounces a flea once, and so does one that comes in time', () => {
    for (const from of [1, 2]) {
        const game = named('flea-circus');
        game.cushion = from;
        game.rest = 99;
        game.fleas = [{ path: [{ id: 'flea-1-low-2' }, { id: 'land-1', place: 1 }, { id: 'flea-2-low-0' }], step: 0, caught: false }];
        game.beat();
        if (from === 2) { assert.equal(game.score, 0); game.press('left'); }
        game.press('left');
        game.press('right');
        assert.equal(game.score, 1);
        game.beat();
        assert.equal(game.misses, 0);
        game.beat(); // home
        assert.deepEqual([game.score, game.fleas.length], [3, 0]);
    }
});

test('Flea Circus: straight across in Game A, from both sides and back again in Game B', () => {
    const seen = { a: new Set(), b: new Set() };
    for (const mode of ['a', 'b']) {
        const game = named('flea-circus', mode);
        for (let i = 0; i < 500; i++) {
            const from = game.side();
            const places = game.route(from).filter((s) => s.place !== undefined).map((s) => s.place);
            assert.ok(places.length <= 7 && places.every((p, k) => k === 0 || Math.abs(p - places[k - 1]) === 1));
            seen[mode].add(places.join(''));
        }
    }
    assert.deepEqual([...seen.a], ['012']);
    for (const way of ['012', '210', '0', '2', '010', '212', '01212']) assert.ok(seen.b.has(way), way);
});

test('Jam Raid: the last step scores 2, the one before 1, and in Game B that one comes back', () => {
    for (const mode of ['a', 'b']) {
        const game = named('jam-raid', mode, 1);
        game.raiders = [{ corner: 'ul', step: 3 }, { corner: 'lr', step: 3 }, { corner: 'll', step: 2 }];
        game.press('ul');
        assert.equal(game.score, 2);
        game.press('ll');
        assert.equal(game.score, 2, 'two steps off is out of reach');
        game.press('lr');
        assert.equal(game.score, mode === 'a' ? 3 : 2);
        const back = game.raiders.find((r) => r.corner === 'lr');
        assert.ok(mode === 'a' ? !back : back.step < 3);
        assert.equal(game.water, 0);
        game.raiders.push({ corner: 'ur', step: 3 });
        game.press('ur');
        assert.ok(game.raiders.some((r) => r.corner === 'ur'), 'an empty can wets nobody');
    }
});

test('Jam Raid: a raider still on the last step at the beat takes a jar', () => {
    const game = named('jam-raid', 'a', 1);
    game.raiders = [{ corner: 'ur', step: 3 }];
    game.update(2000);
    assert.equal(game.misses, 1);
    assert.deepEqual(game.missed, ['raider-ur-3', 'jar-ur']);
});

test('Goats to Bed: goats go end to end in Game A, and some turn halfway in Game B', () => {
    for (const mode of ['a', 'b']) {
        let halfway = 0;
        for (let seed = 1; seed <= 40; seed++) {
            const game = named('goats-to-bed', mode, seed);
            const setOff = game.setOff.bind(game);
            game.setOff = (goat) => {
                const from = goat.path[0];
                setOff(goat);
                if (!goat.bed && goat.path.at(-1) === from) halfway++;
                assert.ok(goat.path.every((c, k) => Math.abs(c - (goat.path[k - 1] ?? from)) <= 1), 'no jumps');
            };
            for (let ms = 0; ms < 60_000 && !game.over; ms += 10) {
                game.update(10);
                const advice = game.advise();
                if (advice && ms % 150 === 0) game.press(advice);
            }
        }
        assert.equal(halfway > 0, mode === 'b');
    }
});

test('Goats to Bed: a tired goat lies down for 5, and no pillow is a miss', () => {
    const game = named('goats-to-bed', 'a', 1);
    game.goats = [{ row: 0, path: [0], turns: 1, safe: false }];
    game.rest = 99;
    game.turnBack();
    assert.equal(game.score, 1);
    for (let k = 0; k < 2; k++) game.beat();
    assert.equal(game.score, 6);
    assert.ok(game.lit().includes('asleep-0') && game.goats.length === 0);
    game.goats = [{ row: 2, path: [4], turns: 3, safe: false }];
    game.beat();
    assert.deepEqual([game.misses, game.missed], [1, ['out-r-2']]);
});
