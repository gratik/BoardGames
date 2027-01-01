import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/science/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing science game: ${id}`);
    return g;
}

test('science catalog has all 5 toybox games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('orbit-sling launches probe and bends trajectory under gravity', () => {
    const g = byId('orbit-sling').create({ mode: 'a' });
    g.launch();
    assert.ok(g.probe);
    const vx0 = g.probe.vx;
    g.tick(0.05);
    assert.ok(g.probe !== null && g.probe.vx !== vx0);
});

test('prism-ray solves Bench A and Bench B cleanly', () => {
    const a = byId('prism-ray').create({ mode: 'a' });
    a.flip(0, 2);
    a.flip(2, 2);
    assert.equal(a.flip(2, 4), true);
    assert.equal(a.over, true);

    const b = byId('prism-ray').create({ mode: 'b' });
    b.flip(0, 4);
    b.flip(2, 2);
    assert.equal(b.flip(4, 2), true);
    assert.equal(b.over, true);
});

test('periodic-match scores correct answers and tracks deck progress', () => {
    const g = byId('periodic-match').create({ mode: 'a', rng: () => 0.2 });
    const ans = g.cur.name;
    assert.equal(g.answer(ans), true);
    assert.ok(g.score >= 120);
    assert.equal(g.idx, 1);
});

test('wave-tune awards max bonus on exact frequency and amplitude lock', () => {
    const g = byId('wave-tune').create({ mode: 'a', rng: () => 0.2 });
    g.f = g.target.f;
    g.a = g.target.a;
    assert.equal(g.lock(), 300);
    assert.equal(g.score, 300);
});

test('star-finder traces all constellations in sequence', () => {
    const g = byId('star-finder').create({ mode: 'a' });
    assert.equal(g.clickStar(2), false);
    for (let s = 0; s < 3; s++) {
        const len = g.cur.stars.length;
        for (let i = 0; i < len; i++) assert.equal(g.clickStar(i), true);
    }
    assert.equal(g.over, true);
});
