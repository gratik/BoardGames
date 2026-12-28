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
const BUTTONS = { pull: ['left', 'right', 'pull', 'pull'], sides: ['left', 'right', 'left', 'right'], corners: CORNERS, lifts: CORNERS, rows: CORNERS, duel: CORNERS };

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
            for (let ms = 0; ms < 120_000 && !game.over; ms += 10) game.update(10);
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
        for (let seed = 1; seed <= 60 && unseen.size > 0; seed++) {
            const chance = seeded(seed * 7919);
            const careless = (advice) => (chance() < 0.7 ? advice : BUTTONS[handheld.pad ?? 'sides'][Math.floor(chance() * 4)]);
            play(handheld, seed % 2 ? 'a' : 'b', seed, 150 * (1 + seed % 4), handheld.memory && seed % 2 ? 12 : 300,
                (g) => { for (const id of [...g.lit(), ...g.missed]) unseen.delete(id); }, careless);
        }
        // A player who stands still also sees the hazards that build up slowly.
        for (let seed = 1; seed <= 8 && unseen.size; seed++) {
            play(handheld, 'a', seed, 120, 300,
                g => { for (const id of [...g.lit(), ...g.missed]) unseen.delete(id); }, () => null);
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
