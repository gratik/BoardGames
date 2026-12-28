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
const BUTTONS = { sides: ['left', 'right', 'left', 'right'], corners: CORNERS, lifts: CORNERS, rows: CORNERS, bat: ['up', 'down', 'hit', 'hit'] };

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

test('Hippo Post: in Game A the middle hippo keeps still for a player who keeps moving', () => {
    for (const mode of ['a', 'b']) {
        let ducked = false;
        for (let seed = 1; seed <= 20; seed++) {
            play(GAMES.find((g) => g.id === 'hippo-post'), mode, seed, 120, 300, (g) => { ducked ||= g.hippos[3].at === 4; });
        }
        assert.equal(ducked, mode === 'b');
    }
});

test('a lucky spell comes at 200 and 500 without a miss, and with misses they are forgiven', () => {
    for (const id of ['jam-raid', 'snow-business', 'hippo-post']) {
        const game = named(id, 'a', 1);
        game.point(200);
        assert.ok(game.chance >= 30_000);
        game.update(100);
        assert.equal(game.chance, game.chanceMs - 100);
        const other = named(id, 'a', 1);
        other.misses = 2;
        other.point(200);
        assert.deepEqual([other.misses, other.chance], [0, 0]);
    }
});

test('Jam Raid: 2 for a raider on the last step, 5 in the lucky spell, and nothing any sooner', () => {
    const game = named('jam-raid', 'b', 1);
    game.raiders = [{ corner: 'ul', step: 3 }, { corner: 'lr', step: 3 }, { corner: 'll', step: 4 }];
    game.press('ul');
    game.press('lr');
    assert.deepEqual([game.score, game.raiders.length], [2, 2]);
    game.chance = 1000;
    game.press('ll');
    assert.equal(game.score, 7);
    game.raiders = [{ corner: 'ur', step: 3 }];
    game.update(2000);
    assert.deepEqual([game.misses, game.missed], [1, ['raider-ur-3', 'jar-ur']]);
});

test('Jam Raid: three corners in Game A, others after a miss, and all four in Game B', () => {
    for (const mode of ['a', 'b']) {
        const quiet = new Set();
        for (let seed = 1; seed <= 20; seed++) {
            const game = named('jam-raid', mode, seed);
            for (let life = 0; life < 2; life++) {
                const seen = new Set();
                for (let k = 0; k < 400; k++) {
                    game.arrive();
                    for (const r of game.raiders) seen.add(r.corner);
                    game.raiders = [];
                }
                assert.equal(seen.size, mode === 'a' ? 3 : 4);
                const before = game.quiet;
                game.restart();
                quiet.add(game.quiet);
                if (mode === 'a') assert.notEqual(game.quiet, before);
            }
        }
        assert.equal(quiet.size, mode === 'a' ? 4 : 1);
    }
});

test('Goats to Bed: two goats or three, who climb, pretend and take every way out', () => {
    for (const mode of ['a', 'b']) {
        const exits = new Set();
        let climbs = 0;
        let pretends = 0;
        for (let seed = 1; seed <= 40; seed++) {
            const game = named('goats-to-bed', mode, seed);
            for (let ms = 0; ms < 60_000 && !game.over; ms += 10) {
                const before = game.goats.map((g) => g.path);
                game.update(10);
                assert.equal(game.goats.length, (mode === 'a' ? 2 : 3) - (game.missed.length ? 1 : 0));
                for (const { path } of game.goats.filter((g) => !before.includes(g.path))) {
                    exits.add(`${path.at(-1).r}-${path.at(-1).c}`);
                    climbs += path.some((p) => p.r !== path[0].r);
                    pretends += path.filter((p, k) => k > 0 && k < path.length - 1 && [1, 3].includes(p.c) && path[k - 1].c === path[k + 1].c).length;
                    assert.ok(path.every((p, k) => k === 0 || Math.abs(p.r - path[k - 1].r) + Math.abs(p.c - path[k - 1].c) <= 1), 'no jumps');
                }
                const advice = game.advise();
                if (advice && ms % 150 === 0) game.press(advice);
            }
        }
        assert.equal(exits.size, 6);
        assert.ok(climbs > 20 && pretends > 20);
    }
});

test('Goats to Bed: 2 for a pillow in time, and no pillow is a miss', () => {
    const game = named('goats-to-bed', 'a', 1);
    game.goats = [{ path: [{ r: 1, c: 0 }], safe: false }];
    game.press('ul');
    assert.equal(game.score, 2);
    game.goats = [{ path: [{ r: 2, c: 4 }], safe: false }];
    game.beat();
    assert.deepEqual([game.misses, game.missed], [1, ['out-r-2']]);
});

test('Mind the Cat: 5 for the fridge, only while it is open, and no way back into the hole', () => {
    const game = named('mind-the-cat', 'a', 1);
    game.press('right');
    game.press('left');
    assert.equal(game.mouse, 1);
    game.mouse = 5;
    game.open = false;
    game.press('right');
    assert.deepEqual([game.mouse, game.score], [5, 0]);
    game.open = true;
    game.press('right');
    assert.deepEqual([game.mouse, game.score], [6, 5]);
    game.passing(1000);
    assert.equal(game.mouse, 0);
});

test('Mind the Cat: every third thing on the floor scores 1, and Game B is harder', () => {
    const shut = {};
    for (const mode of ['a', 'b']) {
        const game = named('mind-the-cat', mode, 3);
        let landed = 0;
        shut[mode] = 0;
        for (let k = 0; k < 3000; k++) {
            game.beat();
            game.hold = 0;
            assert.ok(game.things.every((t, i) => game.things.every((u, j) => i === j || t.row !== u.row)), 'one lands at a time');
            if (game.broken) landed++;
            if (!game.open) shut[mode]++;
        }
        assert.ok(landed > 500);
        assert.equal(game.score, Math.floor(landed / 3));
    }
    assert.ok(shut.b > shut.a * 1.2);
    assert.ok(named('mind-the-cat', 'b', 1).beatMs() < named('mind-the-cat', 'a', 1).beatMs());
});

test('Snow Business: 2 for a ball, 3 for one the fox sent, and it comes twice as fast', () => {
    const game = named('snow-business', 'a', 1);
    game.rest = game.foxFor = 999;
    game.fox = 1;
    game.balls = [{ row: 1, step: 5, speed: 1 }];
    game.press('hit');
    assert.equal(game.score, 2);
    let beats = 0;
    while (game.balls.length === 0) { game.beat(); assert.ok(++beats < 10); }
    beats = 0;
    while (game.balls[0].step < 5) { game.beat(); beats++; }
    assert.equal(beats, 3);
    game.press('hit');
    assert.equal(game.score, 5);
    game.fox = -1;
    for (let k = 0; k < 10; k++) game.beat();
    assert.deepEqual([game.balls.length, game.back.length], [0, 0], 'nobody sends that one back');
    game.chance = 1000;
    game.balls = [{ row: 1, step: 5, speed: 1 }];
    game.press('hit');
    assert.equal(game.score, 10);
});

test('Snow Business: a swing at nothing holds you up, and a hit does not', () => {
    const game = named('snow-business', 'a', 1);
    game.press('hit');
    game.passing(300);
    game.press('up');
    assert.equal(game.row, 1);
    game.passing(200);
    game.press('up');
    assert.equal(game.row, 2);
    game.balls = [{ row: 2, step: 5, speed: 1 }];
    game.press('hit');
    game.press('down');
    assert.equal(game.row, 1);
});

test('Hippo Post: 3 for a parcel, only while the friend is there, and no going back with it', () => {
    const game = named('hippo-post');
    for (const b of ['right', 'left']) game.press(b);
    assert.equal(game.place, 1);
    for (let i = 0; i < 5; i++) game.press('right');
    assert.deepEqual([game.place, game.score], [5, 0]);
    game.friend = true;
    assert.ok(game.lit().includes('friend'));
    game.press('right');
    assert.deepEqual([game.place, game.score, game.hasParcel], [6, 3, false]);
});

test('Hippo Post: the way back scores 12 if quick, 2 if slow, and the next parcel is ready', () => {
    for (const [ms, points] of [[1000, 12], [7000, 7], [30_000, 2]]) {
        const game = named('hippo-post');
        Object.assign(game, { place: 6, hasParcel: false, returnMs: ms });
        for (let i = 0; i < 6; i++) game.press('left');
        assert.deepEqual([game.score, game.place, game.hasParcel], [points, 0, true]);
    }
});

test('Hippo Post: a hippo ducks only when there was somewhere to step to', () => {
    const duck = (place, left, right, here, friend = false) => {
        const game = named('hippo-post');
        Object.assign(game, { place, here, friend });
        game.hippos[place].at = 3;
        if (place > 1) game.hippos[place - 1].at = left;
        if (place < 5) game.hippos[place + 1].at = right;
        game.beat();
        return game.misses;
    };
    assert.equal(duck(2, -1, 4, 1000), 1);
    assert.equal(duck(2, -1, 4, 100), 0); // only just stepped on
    assert.equal(duck(2, 3, 4, 1000), 0); // nowhere to go
    assert.equal(duck(5, 4, null, 1000), 0); // nor here, while nobody takes the parcel
    assert.equal(duck(5, 4, null, 1000, true), 1);
    assert.equal(duck(1, null, 4, 1000), 0); // nor back to the bank with it
});

test('Hippo Post: no new weed in the lucky spell', () => {
    for (const chance of [0, 1000]) {
        const game = named('hippo-post', 'b');
        game.chance = chance;
        for (let i = 0; i < 20; i++) game.weed();
        assert.equal(game.hippos.some((h) => h.at >= 0 && h.at !== null), chance === 0);
    }
});

test('Flea Circus: 1 for each bounce, even a late one, and 1 for getting across', () => {
    for (const from of [1, 2]) {
        const game = named('flea-circus');
        game.cushion = from;
        game.rest = 99;
        game.fleas = [{ path: [{ id: 'flea-1-2' }, { id: 'land-1', place: 1 }, { id: 'flea-2-0' }], step: 0, caught: false }];
        game.beat();
        if (from === 2) { assert.equal(game.score, 0); game.press('left'); }
        game.press('left');
        game.press('right');
        assert.equal(game.score, 1);
        game.beat();
        assert.equal(game.misses, 0);
        game.beat();
        assert.deepEqual([game.score, game.fleas.length], [2, 0]);
    }
});

test('Flea Circus: one way in Game A, both ways in Game B, and always right across', () => {
    for (const mode of ['a', 'b']) {
        const game = named('flea-circus', mode);
        const ways = new Set();
        for (let i = 0; i < 100; i++) ways.add(game.route(game.side()).map((s) => s.place).filter((p) => p !== undefined).join(''));
        assert.deepEqual([...ways].sort(), mode === 'a' ? ['012'] : ['012', '210']);
    }
});
