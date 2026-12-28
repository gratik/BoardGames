import { test } from 'node:test';
import assert from 'node:assert/strict';
import bill from '../../src/BoardGames.App/wwwroot/handhelds/games/bill-collector.js';
import bears, { DENS, maze, solve, walk } from '../../src/BoardGames.App/wwwroot/handhelds/games/let-sleeping-bears-lie.js';

const keys = { u: 'up', d: 'down', l: 'left', r: 'right' };
function advance(g, ms) {
    while (ms > 0) {
        const step = Math.min(ms, 100);
        g.update(step);
        ms -= step;
    }
}

test('Every den and reflection leaves two seconds to look and a quarter second per step', () => {
    for (const mode of ['a','b']) for (let index = 0; index < DENS; index++) {
        if (mode === 'b' && index === 10) continue;
        for (let flip = 0; flip < 4; flip++) {
            const board = maze(index, flip);
            const path = solve(board);
            assert.ok(path && path.length <= 15);
            if (index >= 2) assert.equal(solve(board, false), null);
            const g = bears.create({ mode });
            Object.assign(g, { index, flip, round: mode === 'a' ? index : 40 });
            g.restart();
            assert.equal(g.seconds, mode === 'a' ? 40 : 7);
            advance(g, 2000);
            for (const c of path) {
                advance(g, 250);
                g.press(keys[c]);
            }
            assert.equal(g.misses, 0);
            assert.equal(g.score, 100 + (mode === 'a' ? 40 : 7) - Math.floor(2 + path.length / 4));
        }
    }
});

test('Blocks need empty space, rocks stay put and the edges do not wrap', () => {
    const b = { rocks: [1], front: 0, clock: 12 };
    for (const [p,logs,k] of [[0,[],'right'],[7,[],'right'],[8,[],'left'],[9,[10,11],'right'],
        [10,[11],'right'],[17,[9],'up'],[6,[7],'right']])
        assert.equal(walk(b,p,logs,k), null);
    assert.deepEqual(walk(b,9,[10],'right'), { mouse: 10, logs: [11] });
});

test('Three bumps reset the same den at a cost and cannot buy extra time', () => {
    const g = bears.create({ rng: () => 0 });
    g.press('right');
    advance(g, 650);
    for (let i = 0; i < 3; i++) g.press('up');
    assert.deepEqual([g.mouse,g.seconds,g.sinceBeat], [9,37,650]);
    g.seconds = 3;
    for (let i = 0; i < 3; i++) g.press('up');
    assert.equal(g.misses, 1);
    const before = g.lit();
    g.press('right');
    g.update(1499);
    assert.deepEqual(g.lit(), before);
    g.update(1);
    assert.equal(g.seconds,40);
    g.point(600);
    assert.deepEqual([g.progress,g.misses], [6,1]);
});

test('Every eleventh den scrolls only in A. A wall carries the mouse or crushes it', () => {
    for (const mode of ['a','b']) {
        const g = bears.create({ mode, rng: () => 0 });
        for (let n = 0; n < 45; n++) {
            assert.equal(g.index === 10, mode === 'a' && n % 11 === 10);
            assert.equal(g.seconds, mode === 'a' ? 40 : Math.max(7,40-n));
            for (const c of solve(g)) g.press(keys[c]);
        }
    }
    const g = bears.create({ rng: () => 0 });
    g.round = 10;
    g.next();
    advance(g, 3000);
    assert.ok(g.missed.includes('crush'));
    g.update(1500);
    g.press('up');
    advance(g, 3000);
    assert.deepEqual([g.front,g.mouse,g.misses], [1,25,1]);
});

test('A landing waits a beat. A fourth catch and a breached vault each cost one miss', () => {
    for (const load of [0,3]) {
        const g = bill.create({});
        Object.assign(g, { air: [{ x: 4, step: 5 }], load });
        g.update(g.beatMs()-1);
        g.press('right');
        assert.deepEqual([g.score,g.load,g.misses], load ? [0,3,1] : [1,1,0]);
        if (load) {
            const before = g.lit();
            g.press('right');
            g.update(1499);
            assert.deepEqual(g.lit(),before);
            g.update(1);
            assert.deepEqual([g.air,g.load,g.misses], [[],0,1]);
        }
    }
    const g = bill.create({});
    g.air = [{ x: 2, step: 5 }];
    g.update(g.beatMs());
    assert.ok(g.missed.includes('open'));
    assert.equal(g.misses,1);
});

test('Six on the left burn the store. Surplus counts, the right drain pays nothing and the lid reopens', () => {
    for (const mode of ['a','b']) for (const threshold of [200,500]) {
        const g = bill.create({ mode });
        Object.assign(g, { x: 1, load: 3, fuse: 5, lid: 16, score: threshold-10, misses: 2 });
        g.press('left');
        if (mode === 'b') {
            assert.equal(g.load,3);
            for (let i = 0; i < 10; i++) {
                g.air = [];
                g.beat();
            }
        }
        assert.deepEqual([g.load,g.score,g.fuse,g.misses], [0,threshold+10,2,0]);
        assert.ok(g.lit().includes('fire'));
        Object.assign(g, { x: 5, load: 3 });
        g.press('right');
        assert.deepEqual([g.load,g.score,g.fuse], [0,threshold+10,2]);
    }
});

function simulate(h, choose, interval, seconds, count) {
    let total = 0, time = 0, survivors = 0, max = 0, misses = 0;
    for (let seed = 1; seed <= count; seed++) {
        let s = seed;
        const rng = () => ((s = (Math.imul(s,1664525) + 1013904223) >>> 0) / 4294967296);
        const g = h.create({ mode: seed % 2 ? 'a' : 'b', rng });
        let ms = 0;
        while (!g.over && ms < seconds*1000) {
            const key = !g.hold && choose(g,ms/interval);
            if (key) g.press(key);
            advance(g, interval);
            ms += interval;
            g.sounds.length = 0;
            misses = Math.max(misses,g.misses);
        }
        if (!g.over) survivors++;
        time += ms;
        total += g.score;
        max = Math.max(max,g.score);
    }
    return { mean: total/count, seconds: time/count/1000, survivors, max, misses };
}

test('Shortcut trials across both modes', () => {
    const follow = (g,to) => g.x === to ? null : g.x < to ? 'right' : 'left';
    const catchOnly = g => follow(g,g.air[0]?.x ?? g.x);
    for (const h of [bill,bears]) {
        const choices = {
            idle: () => null,
            repeat: () => 'right',
            active: g => g.advise(),
            ...(h === bill ? {
                catchOnly,
                sweep: (_,i) => i%12 < 6 ? 'right' : 'left',
                park: g => follow(g,0),
                leftOnly: g => g.load === 3 ? follow(g,0) : catchOnly(g),
                rightOnly: g => g.load === 3 ? follow(g,6) : catchOnly(g),
            } : {
                noPush: g => {
                    const key = g.advise();
                    return key && walk(g,g.mouse,g.logs,key)?.logs === g.logs ? key : null;
                },
                horizontal: (_,i) => i%16 < 8 ? 'right' : 'left',
            }),
        };
        for (const [name,choose] of Object.entries(choices)) {
            const stats = simulate(h,choose,h === bears ? 250 : 160,180,1000);
            console.log(h.name,name,stats);
            if (name === 'active') assert.equal(stats.misses,0);
            else {
                assert.equal(stats.survivors,0);
                assert.ok(stats.mean < 150);
            }
        }
    }
});
