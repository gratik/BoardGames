import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/reflex/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing reflex game: ${id}`);
    return g;
}

test('reflex catalog has all 5 timing games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('reaction-lab handles false starts and clean green triggers', () => {
    const g = byId('reaction-lab').create({ mode: 'b', rng: () => 0.1 });
    assert.equal(g.trigger(1000), 'started');
    assert.equal(g.phase, 'wait');
    // False start adds penalty and moves heat forward
    assert.equal(g.trigger(1100), 550);
    // Clean green hit
    g.phase = 'go'; g.goAt = 2000;
    assert.equal(g.trigger(2250), 250);
    g.stop();
});

test('whirl-stop awards jackpot on top bulb and finishes after 5 rounds', () => {
    const g = byId('whirl-stop').create({ mode: 'a' });
    g.pos = 0;
    assert.equal(g.act(), true);
    assert.equal(g.score, 300);
    for (let i = 0; i < 4; i++) g.act();
    assert.equal(g.over, true);
});

test('stack-tower slices overhang and ends on miss', () => {
    const g = byId('stack-tower').create({ mode: 'a' });
    g.cur.x = 180; // 140px overlap with [160, 320]
    assert.equal(g.act(), true);
    assert.equal(g.blocks.length, 2);
    assert.equal(g.blocks[1].w, 140);
    g.cur.x = 400; // zero overlap
    assert.equal(g.act(), false);
    assert.equal(g.over, true);
});

test('echo-grid advances level on complete recall and ends on wrong tile', () => {
    let k = 0;
    const seq = () => ((++k * 0.37) % 1);
    const g = byId('echo-grid').create({ mode: 'a', rng: seq });
    // ensure deterministic targets
    const targets = [...g.target];
    for (const t of targets) assert.equal(g.tap(t), true);
    assert.equal(g.level, 2);
    const wrong = [0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15].find((i) => !g.target.has(i));
    assert.equal(g.tap(wrong), false);
    assert.equal(g.over, true);
});

test('color-clash scores ink color rather than word text', () => {
    const g = byId('color-clash').create({ mode: 'a', rng: () => 0.25 });
    const ink = g.cur.ink;
    assert.equal(g.answer(ink), true);
    assert.ok(g.score > 100);
    const wrong = ['RED', 'BLUE', 'GREEN', 'AMBER'].find((c) => c !== g.cur.ink);
    assert.equal(g.answer(wrong), false);
    assert.equal(g.streak, 0);
});
