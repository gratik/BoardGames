import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/atlas/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing atlas game: ${id}`);
    return g;
}

test('atlas catalog has all 5 geography games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('flag-match scores right flag and advances', () => {
    const g = byId('flag-match').create({ mode: 'a', rng: () => 0.2 });
    assert.equal(g.answer(g.cur.name), true);
    assert.equal(g.score, 150);
});

test('capital-dash scores correct capital', () => {
    const g = byId('capital-dash').create({ mode: 'a', rng: () => 0.2 });
    assert.equal(g.answer(g.cur.cap), true);
    assert.equal(g.score, 150);
});

test('time-zones verifies UTC offset match', () => {
    const g = byId('time-zones').create({ mode: 'a', rng: () => 0.2 });
    assert.equal(g.answer(g.cur.utc), true);
    assert.equal(g.score, 175);
});

test('meridian-hop checks homeland continent', () => {
    const g = byId('meridian-hop').create({ mode: 'a', rng: () => 0.2 });
    assert.equal(g.answer(g.cur.place), true);
    assert.equal(g.score, 175);
});

test('latitude-dial awards 300 for exact city latitude', () => {
    const g = byId('latitude-dial').create({ mode: 'a' });
    g.guess = g.cur.lat;
    assert.equal(g.lock(), 300);
    assert.equal(g.score, 300);
});
