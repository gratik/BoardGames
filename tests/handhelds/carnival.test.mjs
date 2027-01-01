import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/carnival/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing carnival game: ${id}`);
    return g;
}

test('carnival catalog has all 5 boardwalk booth games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('duck-pond flips ducks and ends after 5 picks', () => {
    const g = byId('duck-pond').create({ mode: 'a', rng: () => 0.3 });
    for (let i = 0; i < 5; i++) assert.equal(g.pickDuck(i), true);
    assert.equal(g.over, true);
    assert.ok(g.score > 0);
});

test('balloon-dart pops targeted balloon and tracks remaining darts', () => {
    const g = byId('balloon-dart').create({ mode: 'a' });
    const b = g.balloons[0];
    assert.equal(g.throwAt(b.x, b.y), true);
    assert.equal(b.popped, true);
    assert.equal(g.darts, 9);
});

test('high-striker rings the bell at peak strength and ends after 3 swings', () => {
    const g = byId('high-striker').create({ mode: 'a' });
    g.phase = Math.PI / 2; // sin = 1 => 100%
    assert.equal(g.act(), 100);
    assert.equal(g.score, 400);
    g.act(); g.act();
    assert.equal(g.over, true);
});

test('shell-shuffle tracks pearl accurately across swaps', () => {
    const g = byId('shell-shuffle').create({ mode: 'a', rng: () => 0.25 });
    g.shuffle();
    assert.equal(g.phase, 'guess');
    assert.equal(g.pick(g.pearlAt), true);
    assert.equal(g.score, 200);
});

test('coin-toss lands coins on saucers and ends after 6 tosses', () => {
    const g = byId('coin-toss').create({ mode: 'a', rng: () => 0.5 }); // exact zero wobble
    assert.equal(g.toss(240, 92), 250);
    for (let i = 0; i < 5; i++) g.toss(10, 10);
    assert.equal(g.over, true);
});
