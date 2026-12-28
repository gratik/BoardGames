// The handheld games' rules, run in Node with no browser: node --test tests/handhelds/*.test.mjs
import { visitRareSegments } from './rare-segments.mjs';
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
const BUTTONS = {
    jump: ['left', 'right', 'jump', 'jump'], flap: ['left', 'right', 'flap', 'flap'],
    hose: ['up', 'down', 'left', 'right'], pull: ['left', 'right', 'pull', 'pull'], sides: ['left', 'right', 'left', 'right'], corners: CORNERS, lifts: CORNERS, rows: CORNERS, bat: ['up', 'down', 'hit', 'hit'], duel: CORNERS, arrows: ['left', 'right', 'up', 'down'] };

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
        const target = handheld.target ?? (handheld.memory && mode === 'a' ? 60 : 1200);
        test(`${handheld.name}, Game ${mode.toUpperCase()}: a quick player never has to miss`, () => {
            for (let seed = 1; seed <= 8; seed++) {
                let misses = 0;
                const game = play(handheld, mode, seed, 120, target, (g) => { misses = Math.max(misses, g.misses); });
                assert.equal(misses, 0, `seed ${seed} missed at ${game.score}`);
                assert.ok(game.score >= target, `seed ${seed} stopped at ${game.score}`);
            }
        });

        if (!handheld.target) test(`${handheld.name}, Game ${mode.toUpperCase()}: doing nothing ends the game after three misses`, () => {
            const game = handheld.create({ mode, rng: seeded(3) });
            for (let ms = 0; ms < (handheld.idleMs ?? 120_000) && !game.over; ms += 10) game.update(10);
            assert.ok(game.over);
            assert.equal(game.misses, 3);
            game.press('left'); // too late: nothing to break
        });

        test(`${handheld.name}, Game ${mode.toUpperCase()}: every segment it lights is drawn`, () => {
            const { segments } = handheld.art();
            const lit = new Set();
            play(handheld, mode, 5, 500, handheld.memory && mode === 'a' ? 20 : 400, (g) => { for (const id of [...g.lit(), ...g.missed]) lit.add(id); });
            assert.deepEqual([...lit].filter((id) => !(id in segments)), []);
        });
    }

    test(`${handheld.name}: nothing is drawn that never shows`, () => {
        const unseen = new Set(Object.keys(handheld.art().segments));
        const look = (g) => { for (const id of [...g.lit(), ...g.missed]) unseen.delete(id); };
        for (let seed = 1; seed <= 60 && unseen.size > 0; seed++) {
            const chance = seeded(seed * 7919);
            const care = seed % 4 === 0 ? 0.98 : 0.7; // some things only show to a player who gets far
            const careless = (advice) => (chance() < care ? advice : BUTTONS[handheld.pad ?? 'sides'][Math.floor(chance() * 4)]);
            play(handheld, seed % 2 ? 'a' : 'b', seed, 150 * (1 + seed % 4), handheld.memory && seed % 2 ? 12 : 300,
                look, careless);
        }
        // A player who stands still also sees the hazards that build up slowly.
        for (let seed = 1; seed <= 8 && unseen.size; seed++) {
            play(handheld, 'a', seed, 120, 300,
                look, () => null);
        }
        if (unseen.size) visitRareSegments(handheld, unseen);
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

/** A chick somewhere in the barn, with nothing on its way unless given. */
function chick(where, mode = 'a') {
    const game = named('free-range', mode);
    game.next = [999, 999];
    game.batIn = 999;
    return Object.assign(game, where);
}

test('Free Range: 1 for a rat that passes under a jump or a rope, and a miss on the ground', () => {
    for (const [place, up] of [[2, true], [3, true], [2, false]]) {
        const game = chick({ place, rats: [{ floor: 0, place: place + 1 }] });
        if (up) game.press('up');
        for (let ms = 0; ms < 2500; ms += 10) game.update(10);
        assert.deepEqual([game.score, game.misses], up ? [1, 0] : [0, 1], `at ${place}`);
    }
    const stepped = chick({ place: 2, rats: [{ floor: 0, place: 3 }] });
    stepped.press('right');
    assert.deepEqual([stepped.misses, stepped.missed], [1, ['chick-l-3', 'rat-l-3']]);
});

test('Free Range: a press right after a rat steps up is soon enough, and so is one just before it comes', () => {
    for (const wait of [10, 400, 780]) {
        const game = chick({ place: 0, rats: [{ floor: 0, place: 2 }] });
        for (let ms = 0; ms < 800 + wait; ms += 10) game.update(10);
        game.press('up');
        for (let ms = 0; ms < 3000; ms += 10) game.update(10);
        assert.deepEqual([game.score, game.misses], [1, 0], `${wait} ms late`);
    }
});

test('Free Range: a bat hits a chick in the air and flies over one on the ground', () => {
    for (const up of [true, false]) {
        const game = chick({ place: 1, bats: [2] });
        if (up) game.press('up');
        game.beat();
        assert.equal(game.misses, up ? 1 : 0);
    }
});

test('Free Range: the apple scores 3, 6 and 9 on its way down, and hangs again for the next chick', () => {
    const fall = (rats, bats, beats) => {
        const game = chick({ floor: 1, place: 2, rats, bats });
        game.press('up');
        for (let i = 0; i < beats; i++) game.beat();
        return game;
    };
    assert.equal(fall([], [3], 1).score, 6);
    assert.equal(fall([{ floor: 0, place: 4 }], [], 2).score, 9);
    const upper = fall([{ floor: 1, place: 1 }], [], 1);
    assert.deepEqual([upper.score, upper.rats.length, upper.misses], [3, 0, 0]);
    assert.equal(fall([], [], 3).apple, 0);
    upper.newChick();
    assert.equal(upper.apple, 4);
});

test('Free Range: the key only when it is close, 20 to 5 for how long it took, and nothing past the edge', () => {
    for (const [took, points] of [[5000, 20], [19_000, 12], [60_000, 5]]) {
        const game = chick({ floor: 1, place: 0, swing: 2, took });
        game.press('up');
        assert.deepEqual([game.score, game.open], [points, 1]);
        for (let ms = 0; ms < 1000; ms += 10) game.update(10);
        assert.deepEqual([game.floor, game.place, game.lit().includes('lock-0')], [0, 0, false]);
    }
    for (const [swing, button] of [[0, 'up'], [1, 'up'], [3, 'up'], [2, 'left']]) {
        const game = chick({ floor: 1, place: 0, swing });
        game.press(button);
        assert.deepEqual([game.misses, game.missed], [1, ['splat']]);
    }
});

test('Free Range: the fourth lock frees the hen for 20 more, and a miss does not close the others', () => {
    const game = chick({ floor: 1, place: 0, swing: 2, open: 3 });
    game.press('up');
    assert.equal(game.score, 40);
    assert.ok(game.lit().includes('hen-out') && !game.lit().includes('hen-in'));
    for (let ms = 0; ms < 2500; ms += 10) game.update(10);
    assert.deepEqual([game.open, game.lit().includes('hen-in')], [0, true]);
    game.open = 2;
    game.miss(['splat']);
    for (let ms = 0; ms < 2000; ms += 10) game.update(10);
    assert.equal(game.open, 2);
});

test('Free Range: points count double from 300 without a miss, until the next one', () => {
    const game = chick({});
    game.point(299);
    game.point();
    game.point();
    assert.equal(game.score, 302);
    game.miss(['splat']);
    for (let ms = 0; ms < 2000; ms += 10) game.update(10);
    game.point();
    assert.equal(game.score, 303);
    const missed = chick({ misses: 1 });
    missed.point(300);
    missed.point();
    assert.deepEqual([missed.score, missed.misses], [301, 0]);
});

test('Free Range: everything on a floor keeps three places apart, and nothing comes in on top of the chick', () => {
    const bats = {};
    for (const mode of ['a', 'b']) {
        bats[mode] = 0;
        for (let seed = 1; seed <= 20; seed++) {
            let old = [];
            play(GAMES.find((g) => g.id === 'free-range'), mode, seed, 120, 600, (g) => {
                for (const line of [[...g.rats.filter((r) => r.floor === 0).map((r) => r.place), ...g.bats], g.rats.filter((r) => r.floor === 1).map((r) => r.place)]) {
                    line.sort();
                    assert.ok(line.every((p, i) => i === 0 || p - line[i - 1] >= 3), line.join());
                }
                for (const r of g.rats.filter((x) => !old.includes(x))) assert.ok(g.up === 'key' || r.floor !== g.floor || r.place !== g.place);
                if (g.bats.includes(4) && !old.includes('bat')) bats[mode]++;
                old = [...g.rats, ...(g.bats.includes(4) ? ['bat'] : [])];
            });
        }
    }
    assert.ok(bats.b > bats.a);
});

test('Cups and Sorcery: 1 or 10 a catch, and more to juggle after 5, 15 and 25', () => {
    for (const mode of ['a', 'b']) {
        const game = named('cups-and-sorcery', mode);
        const worth = mode === 'b' ? 10 : 1;
        game.things = [{ arc: 0, step: 0, way: -1, caught: false }];
        game.press('left');
        game.press('right');
        game.press('left');
        assert.deepEqual([game.score, game.things[0].way], [worth, 1]);
        for (const [caught, things] of [[4, 1], [5, 2], [14, 2], [15, 3], [24, 3], [25, mode === 'b' ? 4 : 3]]) {
            game.score = caught * worth;
            game.restart();
            for (let i = 0; i < 6; i++) game.join();
            assert.equal(game.things.length, things, `Game ${mode} after ${caught}`);
        }
    }
});

test('Cups and Sorcery: the raven and the cat catch cups in Game B only, and give them back', () => {
    for (const mode of ['a', 'b']) {
        const by = new Set();
        let returned = 0;
        for (let seed = 1; seed <= 5; seed++) {
            let held = null;
            play(GAMES.find((g) => g.id === 'cups-and-sorcery'), mode, seed, 120, 1200, (g) => {
                if (g.held) { by.add(g.held.by); assert.equal(g.held.cup.arc, 0); assert.ok(g.lit().includes(`${g.held.by}-cup`)); }
                if (held && !g.held) returned++;
                held = g.held;
            });
        }
        assert.deepEqual([...by].sort(), mode === 'b' ? ['cat', 'raven'] : []);
        assert.equal(returned > 10, mode === 'b');
    }
});

test('Cups and Sorcery: misses are forgiven at 300, and at 3,000 in Game B', () => {
    for (const [mode, score, left] of [['a', 200, 2], ['a', 300, 0], ['b', 500, 2], ['b', 3000, 0]]) {
        const game = named('cups-and-sorcery', mode);
        game.misses = 2;
        game.point(score);
        assert.equal(game.misses, left);
    }
});

const nextBeat = game => game.update(game.beatMs() - game.sinceBeat);

test('Octopus Ahoy: each shown pennant has its own sound, repeated on deck', () => {
    const game = named('octopus-ahoy');
    game.row = [...CORNERS, 'lr'];
    for (const key of game.row) {
        assert.ok(game.lit().includes('watch'));
        assert.ok(!game.lit().some(id => id.startsWith('arm-')));
        game.press('lr');
        nextBeat(game);
        assert.ok(game.lit().includes('arm-' + key));
        game.press('ll');
        assert.equal(game.advise(), null);
        assert.deepEqual(game.sounds.splice(0), [key]);
        nextBeat(game);
    }
    const row = [...game.row];
    for (const key of row) {
        assert.ok(game.lit().includes('you'));
        assert.equal(game.score, 0);
        game.update(300);
        assert.equal(game.advise(), key);
        game.press(key);
        assert.deepEqual(game.sounds.splice(0), [key]);
        assert.ok(game.lit().includes('deck-' + key));
    }
    assert.deepEqual([game.misses, game.score], [0, 1]);
    assert.deepEqual(game.row.slice(0, -1), row);
});

test('Octopus Ahoy: late or wrong partway through a row replays it from the start', () => {
    for (const late of [true, false]) {
        const g = named('octopus-ahoy');
        g.row = ['ul', 'ur'];
        for (let i = 0; i < 4; i++) nextBeat(g);
        g.update(2200);
        g.press('ul');
        g.update(2200);
        assert.equal(g.misses, 0);
        if (late) nextBeat(g); else g.press('ll');
        g.press('ur');
        assert.deepEqual([g.misses, g.score, g.hold], [1, 0, 1500]);
        g.update(1500);
        assert.deepEqual(g.row, ['ul', 'ur']);
        nextBeat(g);
        assert.deepEqual(g.memory, ['ul']);
    }
});

test('Octopus Ahoy: showing gets brisker and the speed game leaves time to answer', () => {
    for (const mode of ['a', 'b']) {
        const g = named('octopus-ahoy', mode);
        nextBeat(g);
        const slow = g.beatMs();
        g.score = 1000;
        assert.ok(g.beatMs() < slow && g.beatMs() >= (mode === 'a' ? 290 : 520));
        if (mode === 'a') continue;
        g.update(500);
        g.press(g.row[0]);
        assert.equal(g.score, 1001);
        nextBeat(g);
        nextBeat(g);
        g.press(CORNERS.find(key => key !== g.row[0]));
        assert.equal(g.misses, 1);
    }
});

function duel(left, right, mode = 'b') {
    const g = named('pie-noon', mode);
    g.numbers = [left, right];
    nextBeat(g);
    return g;
}

test('Pie Noon: first to act wins a hit or a dodge, and a mistake costs two', () => {
    for (const [first, second, points] of [
        ['ul', 'lr', [3, 0]], ['lr', 'ul', [0, 2]], ['ll', 'lr', [0, 2]], ['ur', 'ul', [2, 0]],
    ]) {
        const g = duel(9, 1);
        g.press(first);
        g.update(10);
        g.press(second);
        nextBeat(g);
        assert.deepEqual([g.score, g.right], points);
        assert.equal(g.lit().includes('1-splat'), first === 'ul');
        g.press('ur');
        nextBeat(g);
        assert.ok(!g.lit().includes('1-splat'));
    }
});

test('Pie Noon: signs appear together, guesses stand and the reveal varies', () => {
    const waits = new Set();
    for (let seed = 1; seed <= 100; seed++) {
        const g = named('pie-noon', 'b', seed);
        assert.ok(g.numbers.every(n => Number.isInteger(n) && n >= 1 && n <= 9));
        assert.ok(g.wait >= 850 && g.wait <= 1750);
        waits.add(g.wait);
        g.press('ur');
        g.press('lr');
        assert.deepEqual(g.lit(), ['0-ready', '1-ready']);
        nextBeat(g);
        assert.ok(g.lit().includes('0-sign') && g.lit().includes('1-sign'));
        nextBeat(g);
        assert.deepEqual([g.score, g.right], g.numbers[1] >= g.numbers[0] ? [0, 2] : [3, 0]);
    }
    assert.ok(waits.size > 80);
});

test('Pie Noon: both touches count in either order and a shared finish is a draw', () => {
    for (const key of ['ul', 'ur']) {
        const g = duel(4, 4);
        g.score = g.right = 98;
        g.press(key);
        g.update(15);
        g.press(key === 'ul' ? 'ur' : 'ul');
        nextBeat(g);
        nextBeat(g);
        assert.deepEqual([g.score, g.right, g.over, g.record], [99, 99, true, null]);
        const single = duel(4, 4);
        single.press(key);
        nextBeat(single);
        assert.equal(key === 'ul' ? single.score : single.right, 3);
    }
    const g = duel(1, 2);
    g.press('ur');
    g.press('ll');
    nextBeat(g);
    assert.deepEqual([g.score, g.right], [2, 0]);
});

test('Pie Noon: either hand plays solo and only a solo win keeps the margin', () => {
    for (const key of CORNERS) {
        const g = key[0] === 'u' ? duel(7, 2, 'a') : duel(2, 7, 'a');
        g.score = 98;
        g.right = 86;
        g.press(key);
        nextBeat(g);
        assert.equal(g.score, 99);
        nextBeat(g);
        assert.equal(g.record, 13);
    }
    for (const mode of ['a', 'b']) {
        const g = duel(2, 9, mode);
        g.right = 98;
        g.press('ul');
        nextBeat(g);
        nextBeat(g);
        assert.deepEqual([g.right, g.over, g.record], [99, true, null]);
    }
});

test('Pie Noon: guessing pays less than it risks, so one button pressed blind is no way to win', () => {
    const throwing = (left, right) => {
        const g = named('pie-noon', 'b');
        g.numbers = [left, right];
        g.press('ul');
        while (g.phase !== 'result') nextBeat(g);
        return [g.score, g.right];
    };
    assert.deepEqual(throwing(9, 1), [2, 0]);
    assert.deepEqual(throwing(1, 9), [0, 3]);
    for (const key of ['ul', 'll']) {
        let wins = 0;
        for (let seed = 1; seed <= 400; seed++) {
            const g = named('pie-noon', 'a', seed);
            while (!g.over) {
                if (g.phase === 'wait' && !g.moves[0]) g.press(key);
                nextBeat(g);
            }
            if (g.score > g.right) wins++;
        }
        assert.ok(wins < 100, `${key} blind won ${wins} of 400`);
    }
});

test('Pie Noon: a 450 ms player with 95% accuracy wins about half the races', () => {
    const pie = GAMES.find(h => h.id === 'pie-noon');
    let seed = 123, wins = 0, rounds = 0, ms = 0;
    const rng = () => ((seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 4294967296);
    for (let i = 0; i < 5000; i++) {
        const g = pie.create({ rng });
        while (!g.over) {
            if (g.phase === 'up' && !g.moves[0] && g.beatMs() > 450) {
                ms += 450 - g.sinceBeat;
                g.update(450 - g.sinceBeat);
                g.press((g.numbers[0] >= g.numbers[1]) === (rng() < 0.95) ? 'ul' : 'll');
            }
            if (g.phase === 'wait') rounds++;
            ms += g.beatMs() - g.sinceBeat;
            nextBeat(g);
        }
        if (g.score > g.right) wins++;
    }
    assert.ok(wins >= 2300 && wins <= 2700, String(wins));
    assert.ok(ms / rounds >= 2000 && ms / rounds <= 3000);
});

test('Octopus Ahoy: repeated replies have a blank interval and a new deadline', () => {
    const g = named('octopus-ahoy');
    g.row = ['lr', 'lr', 'll'];
    while (!g.listening) nextBeat(g);
    g.press('lr');
    g.update(140);
    assert.ok(g.lit().includes('deck-lr'));
    g.press('lr');
    assert.ok(!g.lit().includes('deck-lr'));
    g.update(80);
    assert.ok(g.lit().includes('deck-lr'));
    g.update(2200);
    g.press('ll');
    assert.deepEqual([g.misses, g.score], [0, 1]);
});

test('Pie Noon: the machine gets faster but leaves a quick player time and sometimes errs', () => {
    let errors = 0;
    for (let seed = 1; seed <= 500; seed++) {
        const opening = named('pie-noon', 'a', seed);
        const late = named('pie-noon', 'a', seed);
        late.score = 98;
        nextBeat(opening);
        nextBeat(late);
        assert.ok(late.cpu < opening.cpu && late.cpu >= 250);
        nextBeat(late);
        assert.ok(late.beatMs() - late.sinceBeat <= 33);
        if (late.moves[1].move !== late.wants(1)) errors++;
    }
    assert.ok(errors > 5 && errors < 50);
});

test('Pie Noon: a quiet round scores nothing and two wrong guesses pay both bakers', () => {
    const g = duel(1, 9);
    nextBeat(g);
    nextBeat(g);
    assert.deepEqual([g.score, g.right, g.misses], [0, 0, 0]);
    g.numbers = [1, 9];
    g.press('ul');
    g.press('lr');
    nextBeat(g);
    nextBeat(g);
    assert.deepEqual([g.score, g.right], [3, 3]);
});

test('Spill the Beans: each pull moves one scoop immediately and empty handles pay nothing', () => {
    for (const side of [0, 1]) {
        const g = named('spill-the-beans');
        g.x = side * 3;
        g.bins = [3, 0, 3, 0];
        const pair = () => g.bins.slice(side * 2, side * 2 + 2);
        for (let n = 1; n <= 3; n++) {
            g.press('pull');
            assert.deepEqual(pair(), [3 - n, n]);
            assert.equal(g.score, n);
        }
        g.press('pull');
        assert.equal(g.score, 3);
        g.y = 1;
        for (let n = 1; n <= 3; n++) {
            g.press('pull');
            assert.deepEqual(pair(), [0, 3 - n]);
            assert.equal(g.score, 3 + 2 * n);
        }
        g.press('pull');
        assert.equal(g.score, 9);
    }
});

test('Spill the Beans: both kinds of overflow wake the right driver and the hold freezes the belt', () => {
    for (const side of [0, 1]) for (const upper of [false, true]) {
        const g = named('spill-the-beans');
        g.x = side * 3;
        g.bins = [3, 3, 3, 3];
        g.pair = [side];
        g.launch();
        assert.ok(g.sounds.includes('rattle'));
        nextBeat(g);
        assert.ok(g.lit().includes('alarm-' + side));
        nextBeat(g);
        assert.ok(!g.lit().includes('alarm-' + side));
        if (upper) while (!g.hold) nextBeat(g);
        else g.press('pull');
        assert.deepEqual(g.missed, ['awake-' + side, 'spill-' + side]);
        assert.deepEqual([g.score, g.misses, g.bins[2 * side]], [0, 1, upper ? 3 : 2]);
        const before = [g.left, g.phase, ...g.bins];
        g.press('pull');
        g.update(1499);
        assert.deepEqual([g.left, g.phase, ...g.bins], before);
        g.update(1);
        if (upper) assert.equal(g.left, g.duration);
        else assert.equal(g.left, before[0]);
    }
});

test('Spill the Beans: gaps, roof, opposite rides and the safe landing', () => {
    const g = named('spill-the-beans');
    g.press('right');
    g.press('right');
    for (let i = 0; i < 6; i++) nextBeat(g);
    assert.deepEqual([g.x, g.y], [2, 0]);
    for (let i = 0; i < 6; i++) nextBeat(g);
    assert.deepEqual([g.x, g.y, g.misses], [2, 0, 0]);
    g.press('left');
    for (let i = 0; i < 6; i++) nextBeat(g);
    assert.deepEqual([g.x, g.y], [1, 2]);
    for (let i = 0; i < 3; i++) nextBeat(g);
    assert.deepEqual(g.missed, ['flat']);
    const fall = named('spill-the-beans');
    for (let i = 0; i < 3; i++) nextBeat(fall);
    fall.press('right');
    assert.deepEqual(fall.missed, ['fall-1-2']);
    fall.update(1500);
    assert.equal(fall.left, 3);
    for (let i = 0; i < 3; i++) nextBeat(fall);
    assert.equal(fall.bins[0] + fall.bins[2], 3);
});

test('Spill the Beans: even four full hoppers allow a rescue from every platform and handle', () => {
    for (let phase = 0; phase < 6; phase++) for (let x = 0; x < 4; x++) {
        for (let y = 0; y <= 2; y++) for (const side of [0, 1]) {
            if (!y && (x === 0 || x === 3)) continue;
            if ((x === 1 || x === 2 && y) && y % 2 !== Math.floor(phase / 3)) continue;
            const g = named('spill-the-beans', 'b');
            Object.assign(g, { x, y, phase, bins: [3, 3, 3, 3], pair: [side], score: 1000 });
            g.launch();
            const duration = g.left;
            for (let n = 0; n < duration; n++) {
                const key = g.advise();
                if (key) g.press(key);
                nextBeat(g);
                assert.equal(g.misses, 0);
            }
            assert.ok(g.score >= 1003);
        }
    }
});

test('Spill the Beans: faster belts in B, a scoop each side per pair and no bonus at 300', () => {
    const g = named('spill-the-beans');
    assert.ok(named('spill-the-beans', 'b').beatMs() < g.beatMs());
    for (let n = 0; n < 50; n++) {
        const first = g.side;
        g.launch();
        assert.notEqual(g.side, first);
        g.launch();
    }
    for (const score of [199, 299, 499]) {
        Object.assign(g, { score, misses: 2, y: 1, bins: [0, 1, 0, 0] });
        g.press('pull');
        assert.deepEqual([g.score, g.misses], [score + 2, score === 299 ? 2 : 0]);
    }
});

test('Spill the Beans: the shortcuts run out of room long before active play', () => {
    const oneSide = (g, i) => g.toHandle(g.bins[i + 1] && (!g.bins[i] || g.bins[i + 1] === 3) ? i + 1 : i);
    const players = {
        left: g => oneSide(g, 0),
        right: g => oneSide(g, 2),
        upper: g => {
            const i = 2 * g.side;
            const ready = j => g.bins[j] && g.bins[j + 1] < 3;
            return g.toHandle(ready(i) ? i : ready(2 - i) ? 2 - i : i);
        },
        fixed: () => 'pull',
        landing: g => g.x < 2 ? 'right' : null,
        active: g => g.advise(),
    };
    for (const [name, choose] of Object.entries(players)) {
        for (let seed = 1; seed <= 1000; seed++) {
            let s = seed;
            const rng = () => ((s = (Math.imul(s, 1664525) + 1013904223) >>> 0) / 4294967296);
            const g = GAMES.find(h => h.id === 'spill-the-beans').create({ mode: seed % 2 ? 'a' : 'b', rng });
            let ms = 0;
            while (!g.over && g.score < 200 && ms < 600000) {
                if (!g.hold) {
                    const key = choose(g);
                    if (key) g.press(key);
                }
                if (name === 'active') assert.equal(g.hold, 0);
                const time = g.hold || g.beatMs();
                ms += time;
                g.update(time);
            }
            if (name === 'active') assert.ok(g.score >= 200 && ms > 60000);
            else assert.ok(g.over && g.score < 25 && ms < 40000, name + ' seed ' + seed);
        }
    }
});

test('Shelf Life: only through a gap, 2 for a page, and the dictionary opens after the last', () => {
    const game = named('shelf-life');
    const shut = [0, 1, 2, 3, 4, 5].find((p) => !game.open(0, p));
    game.place = shut;
    game.press('up');
    assert.equal(game.floor, 0);
    game.place = [0, 1, 2, 3, 4, 5].find((p) => game.open(0, p));
    game.pages = [`1-${game.place}`];
    game.press('up');
    assert.deepEqual([game.floor, game.score, game.pages.length], [1, 2, 0]);
    assert.ok(game.lit().includes('bed'));
    [game.floor, game.place] = [5, 4];
    game.press('right');
    assert.deepEqual([game.score, game.pages.length], [7, 4]);
});

test('Shelf Life: a librarian shows in the doorway first, then crosses the whole floor', () => {
    const game = named('shelf-life');
    [game.floor, game.rest] = [3, 999];
    game.lamps = [{ floor: 0, way: 1, from: game.beats + 1 }];
    const seen = [];
    for (let i = 0; i < 9; i++) { seen.push(game.lit().find((id) => /^(door|lamp)-0/.test(id))); game.beats++; game.beat(); }
    assert.deepEqual(seen, ['door-0-l', 'door-0-l', 'lamp-0-0', 'lamp-0-1', 'lamp-0-2', 'lamp-0-3', 'lamp-0-4', 'lamp-0-5', undefined]);
});

test('Odd Socks: the balcony wants both socks, and the washing carries the gecko off the end', () => {
    const game = named('odd-socks');
    [game.line, game.place, game.got] = [4, 2, 1];
    game.press('up');
    assert.equal(game.line, 4);
    game.got = 3;
    game.press('up');
    assert.deepEqual([game.line, game.score], [5, 5]);
    game.update(700);
    assert.deepEqual([game.line, game.got], [0, 0], 'fresh washing, from the ground');
    for (const l of game.lines) l.clothes.fill(true);
    game.line = 1;
    for (let i = 0; i < 30 && !game.misses; i++) game.beat();
    assert.deepEqual([game.misses, game.missed], [1, ['fallen']]);
});

test('Odd Socks: the last cloud is a miss', () => {
    const game = named('odd-socks');
    for (let i = 0; i < 100 && !game.misses; i++) game.beat();
    assert.deepEqual(game.missed, ['rain']);
});

test('wayThrough does not take waiting where you are for the start of a way', () => {
    const walls = { moves: [null, 'on'], step: (at, move) => (move ? at + 1 : at), done: (at) => at === 3 };
    assert.equal(wayThrough(0, walls), 'on');
});

test('Hush the Bells: a mitten stops a bell and its rope, and the last one wakes them all', () => {
    const game = named('hush-the-bells');
    game.phases = [0, 0, 0, 3]; // three ends low and one high
    game.press('left');
    assert.deepEqual([game.score, game.mitten], [1, true]);
    game.press('right');
    game.press('up');
    assert.ok(game.hangs);
    game.press('up');
    assert.ok(game.hangs, 'nowhere to step off yet');
    game.beats = 3;
    game.press('up');
    assert.deepEqual([game.floor, game.hangs, game.score, game.hushed], [1, false, 4, 0b10]);
    game.press('down');
    assert.equal(game.hangs, false, 'that rope has stopped');
    [game.mitten, game.hushed, game.place] = [true, 0b11010, 1];
    game.press('right');
    assert.deepEqual([game.score, game.hushed], [12, 0]);
});

test('Hush the Bells: someone hanging on a rope is out of the way', () => {
    const game = named('hush-the-bells');
    const sweepers = [{ floor: 0, way: 1, from: game.beats - 2 }];
    assert.ok(game.caught({ ...game.here, place: 1 }, sweepers));
    assert.ok(!game.caught({ ...game.here, place: 1, hangs: true }, sweepers));
});

test('Home by Dark: leaves hide her, a conker frightens the fox once, and the nest wants all three', () => {
    const game = named('home-by-dark');
    game.wood[0] = { bushes: [], leaves: '0-0', thing: '4-0', what: 'nest' };
    const fox = () => ({ at: [...game.at], door: 'right', eyes: 0, sniff: 0 });
    [game.at, game.conker, game.rest] = [[0, 0], true, 999];
    game.fox = fox();
    game.look();
    assert.deepEqual([game.misses, game.conker], [0, true]);
    game.at = [1, 0];
    game.fox = fox();
    game.look();
    assert.deepEqual([game.misses, game.conker, game.fox, game.score], [0, false, null, 3]);
    [game.at, game.found] = [[3, 0], 2];
    game.press('right');
    assert.equal(game.score, 3);
    [game.at, game.found] = [[3, 0], 3];
    game.press('right');
    assert.deepEqual([game.score, game.found], [9, 0]);
    game.fox = fox();
    game.clearing.leaves = '0-0';
    game.look();
    assert.equal(game.misses, 1);
});

test('Home by Dark: every clearing can be walked all over', () => {
    for (let seed = 1; seed <= 200; seed++) {
        const game = named('home-by-dark', 'a', seed);
        assert.deepEqual(game.wood.map((w) => w.what).filter(Boolean).sort(), ['conker', 'hoglet', 'hoglet', 'hoglet', 'nest']);
        for (game.room = 0; game.room < 6; game.room++) {
            for (let c = 0; c < 5; c++) for (let r = 0; r < 3; r++) if (game.free(c, r) && (c || r !== 1)) assert.ok(game.toward([c, r], [0, 1]), `seed ${seed}`);
        }
    }
});
