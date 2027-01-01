import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/sky/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing sky game: ${id}`);
    return g;
}

test('sky catalog has all 8 astronomy games with metadata', () => {
    assert.equal(GAMES.length, 8);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('orrery-planets validates highlighted planetary orbit', () => {
    const g = byId('orrery-planets').create({ mode: 'a' });
    assert.equal(g.guess(g.current.name), true);
    assert.equal(g.score, 120);
});

test('moon-phase checks illuminated lunar phase names', () => {
    const g = byId('moon-phase').create({ mode: 'a' });
    assert.equal(g.guess(g.current.name), true);
    assert.equal(g.score, 120);
});

test('equinox-tilt checks solstice & equinox names', () => {
    const g = byId('equinox-tilt').create({ mode: 'b' });
    g.setLatitude('sydney');
    assert.equal(g.latitude.id, 'sydney');
    assert.equal(g.guess(g.current.name), true);
    assert.equal(g.score, 180);
});

test('meteor-shower checks annual peak month', () => {
    const g = byId('meteor-shower').create({ mode: 'a' });
    assert.equal(g.guess(g.current.peak), true);
    assert.equal(g.score, 125);
});

test('planet-weight awards 250 on exact surface gravity match', () => {
    const g = byId('planet-weight').create({ mode: 'a' });
    g.guess = g.answer;
    assert.equal(g.lock(), 250);
    assert.equal(g.score, 250);
});

test('messier-log and kepler-ratio validate deep-sky types and orbital periods', () => {
    const ml = byId('messier-log').create({ mode: 'a' });
    assert.equal(ml.guess(ml.current.kind), true);
    assert.equal(ml.score, 125);
    const kr = byId('kepler-ratio').create({ mode: 'b' });
    assert.equal(kr.guess(kr.current.answer), true);
    assert.equal(kr.score, 200);
});

test('lens-focus validates refractor magnification ratios', () => {
    const lf = byId('lens-focus').create({ mode: 'a' });
    assert.equal(lf.guess(`${lf.current.mag}×`), true);
    assert.equal(lf.score, 125);
});
