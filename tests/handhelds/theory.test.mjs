import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/theory/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing theory game: ${id}`);
    return g;
}

test('theory catalog has all 5 ear-training games with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('interval-ear validates correct interval matches', () => {
    const g = byId('interval-ear').create({ mode: 'a', rng: () => 0.2 });
    assert.equal(g.answer(g.cur.target.name), true);
    assert.equal(g.score, 150);
});

test('scale-builder completes C Major triad and advances', () => {
    const g = byId('scale-builder').create({ mode: 'a' });
    g.toggle('C'); g.toggle('E');
    assert.equal(g.toggle('G'), true);
    assert.equal(g.score, 250);
    assert.equal(g.idx, 1);
});

test('chord-spell scores right chord quality', () => {
    const g = byId('chord-spell').create({ mode: 'a', rng: () => 0.3 });
    assert.equal(g.answer(g.cur.name), true);
    assert.equal(g.score, 175);
});

test('clef-reader checks treble staff note names', () => {
    const g = byId('clef-reader').create({ mode: 'a', rng: () => 0.2 });
    assert.equal(g.answer(g.cur.name), true);
    assert.equal(g.score, 125);
});

test('tempo-match awards 300 on exact BPM match', () => {
    const g = byId('tempo-match').create({ mode: 'a', rng: () => 0.2 });
    g.guess = g.target;
    assert.equal(g.lock(), 300);
    assert.equal(g.score, 300);
});
