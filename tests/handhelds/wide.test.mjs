import { test } from 'node:test';
import assert from 'node:assert/strict';
import tower from '../../src/BoardGames.App/wwwroot/handhelds/games/bats-in-the-belfry.js';
import pond from '../../src/BoardGames.App/wwwroot/handhelds/games/pop-goes-the-weasel.js';

function tick(g, key) {
    if (key) g.press(key);
    g.update(g.beatMs());
}

const belfry = () => tower.create({ rng: () => .99 });
const fair = () => pond.create({ rng: () => .99 });

test('A board breaks in two jumps. Step sideways above it to scroll the tower.', () => {
    const g = belfry();
    const next = g.top;
    g.press('jump');
    tick(g, 'left');
    assert.equal(g.above.tiles[3], 1);
    tick(g, 'jump');
    assert.equal(g.above.tiles[3], 0);
    assert.equal(g.pose, 'rise');
    tick(g, 'right');
    assert.equal(g.above, next);
    assert.deepEqual([g.floor, g.score, g.x, g.base.tiles[3]], [1,1,4,0]);
    g.above.tiles[4] = 0;
    tick(g, 'jump');
    assert.equal(g.pose, 'rise');
    tick(g);
    assert.deepEqual([g.pose, g.misses], ['rise', 0]);
    tick(g);
    assert.equal(g.misses, 1);
});

test('Walk around either edge. The moving boards carry the ferret and the holes.', () => {
    for (const [start, key, end] of [[0,'left',6],[6,'right',0]]) {
        const g = belfry();
        g.x = start;
        g.builder = 2;
        g.bat = 1;
        tick(g, key);
        assert.deepEqual([g.x,g.misses], [end,0]);
    }
    const g = belfry();
    g.floor = 2;
    g.restart();
    g.base.tiles[1] = 0;
    tick(g);
    tick(g);
    assert.deepEqual([g.x, g.base.tiles[2]], [4,0]);
});

test('A beetle repairs the board behind it. Jump when it reaches you.', () => {
    for (const key of [null, 'jump']) {
        const g = belfry();
        g.builder = 2;
        g.base.tiles[2] = 0;
        tick(g, key);
        assert.equal(g.base.tiles[2], 2);
        assert.equal(g.misses, key ? 0 : 1);
    }
});

test('A swoop, a thorn, a hole or a collapsing floor drops seven floors just once.', () => {
    for (const danger of ['bat','thorn','hole','late']) {
        const g = belfry();
        g.floor = 17;
        if (danger === 'bat') g.bat = 1;
        if (danger === 'thorn') g.base.thorn = 3;
        if (danger === 'hole') g.base.tiles[3] = 0;
        if (danger === 'late') g.age = 7;
        tick(g);
        assert.deepEqual([g.floor,g.misses], [10,1]);
        g.press('jump');
        g.update(1500);
        assert.deepEqual([g.floor,g.key,g.hold], [10,null,0]);
    }
});

test('Four ropes and a trumpet repeat. There are two jumps and two passes.', () => {
    for (let stage = 1; stage <= 10; stage++) {
        for (const catchIt of [false,true]) {
            const g = belfry();
            g.floor = stage*10-1;
            g.climb();
            const horn = stage % 5 === 0;
            assert.equal(g.prize, horn ? 'horn' : 'rope');
            tick(g,'jump');
            assert.equal(g.tries, 1);
            if (catchIt) for (let i = 1; i < 10; i++) tick(g);
            tick(g,'jump');
            assert.equal(g.score, catchIt ? horn ? 31 : 21 : 1);
            assert.equal(g.misses, horn && !catchIt ? 1 : 0);
            if (!g.hold) {
                tick(g,'jump');
                assert.equal(g.prize, null);
            }
        }
    }
});

test('A flap rises, a rest sinks, steering holds height and a gust can carry you off.', () => {
    const g = fair();
    tick(g,'flap');
    assert.equal(g.y,2);
    tick(g,'left');
    assert.deepEqual([g.x,g.y],[1,2]);
    tick(g);
    assert.equal(g.y,1);
    const blown = fair();
    tick(blown,'right');
    tick(blown);
    assert.equal(blown.misses,1);
    const wet = fair();
    tick(wet);
    tick(wet);
    assert.ok(wet.missed.includes('splash2'));
    wet.press('flap');
    wet.update(1500);
    assert.deepEqual([wet.key,wet.y,wet.misses],[null,1,1]);
});

test('A balloon pays once. The value rises after each twenty. A gap breaks the run.', () => {
    const g = fair();
    for (let n = 0; n < 85; n++) {
        while (g.duel) tick(g,g.advise());
        const before = g.score;
        g.column = 3;
        g.y = g.target;
        g.x = 1;
        tick(g,'right');
        tick(g,'left');
        tick(g,'left');
        assert.equal(g.score-before, Math.min(4,1+Math.floor(n/20)));
        assert.equal(g.streak, n+1);
    }
    g.column = 2;
    g.x = 1;
    g.y = g.free;
    tick(g,'right');
    assert.deepEqual([g.streak,g.misses],[0,0]);
});

test('Thorns hit even when crossed between places. A miss keeps the score and restarts the phase.', () => {
    const g = fair();
    g.score = 99;
    g.passed = 3;
    g.column = 2;
    tick(g,'right');
    assert.equal(g.misses,1);
    g.update(1500);
    assert.deepEqual([g.score,g.passed,g.phase],[99,0,1]);
});

test('Every eighth phase lasts thirty beats and pays 50 only after the last volley.', () => {
    const g = fair();
    for (let phase = 1; phase <= 16; phase++) {
        const before = g.score;
        assert.equal(g.duel, phase % 8 === 0);
        for (let i = 0; i < 30; i++) {
            if (g.duel) assert.equal(g.score,before);
            tick(g,g.advise());
        }
        if (phase % 8 === 0) assert.equal(g.score-before,50);
        assert.equal(g.phase,phase+1);
    }
});

test('Only the listed scores forgive misses, even when a prize takes you past one.', () => {
    for (const h of [tower,pond]) for (const score of [200,300,500]) {
        const g = h.create({});
        g.score = score-2;
        g.misses = 2;
        g.point(20);
        assert.equal(g.misses, (h === tower) === (score === 300) ? 0 : 2);
    }
});


for (const h of [tower, pond]) {
    const tactics = {
        active: g => g.advise(),
        idle: () => null,
        left: () => 'left',
        right: () => 'right',
        repeat: () => h.pad,
        noSteering: g => g.advise() === h.pad ? h.pad : null,
        rhythm: g => g.beats % 3 === 2 ? 'left' : h.pad,
        ignore: h === tower
            ? g => g.pose === 'rise' || g.prize ? g.advise() : 'jump'
            : g => g.column === 5 ? 'flap' : g.advise(),
        camp: h === tower
            ? g => g.age < 5 ? null : g.advise()
            : g => g.column === 5 ? g.advise() : g.y < 3 ? 'flap' : 'left',
    };
    test(h.name + ' rewards active play over fixed patterns, camping or ignoring danger', () => {
        for (const [name, choose] of Object.entries(tactics)) {
            let high = 0, longest = 0, total = 0, time = 0;
            for (let seed = 1; seed <= 1000; seed++) {
                let s = seed;
                const rng = () => ((s = (Math.imul(s, 1664525) + 1013904223) >>> 0) / 4294967296);
                const g = h.create({ mode: seed % 2 ? 'a' : 'b', rng });
                let ms = 0;
                while (!g.over && g.score < 1200 && ms < 900000) {
                    const key = choose(g);
                    if (key) g.press(key);
                    const delta = g.hold || g.beatMs();
                    ms += delta;
                    g.update(delta);
                    if (name === 'active') assert.equal(g.hold,0);
                }
                if (name === 'active') assert.ok(g.score >= 1200);
                else assert.ok(g.over, name + ' seed ' + seed);
                high = Math.max(high,g.score);
                longest = Math.max(longest,ms);
                total += g.score;
                time += ms;
            }
            if (name !== 'active') {
                assert.ok(high < 600 && longest < 600000, name);
                assert.ok(total / 1000 < 75 && time / 1000 < 150000, name);
            }
        }
    });
}

test('A press plays the next beat at once, and a second one just after it waits its turn', () => {
    for (const h of [tower, pond]) {
        const g = h.create({ rng: () => .99 });
        g.update(200);
        assert.equal(g.beats, 0);
        g.press('left');
        g.update(16);
        assert.equal(g.beats, 1);
        g.press('left');
        g.update(16);
        assert.equal(g.beats, 1);
        for (let i = 0; i < 9; i++) g.update(16);
        assert.equal(g.beats, 2);
    }
});
