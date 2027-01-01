import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/nav/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing nav game: ${id}`);
    return g;
}

test('nav catalog has all 5 nautical & aviation instruments with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('compass-rose steers heading and scores dead-on bearing', () => {
    const g = byId('compass-rose').create({ mode: 'a', rng: () => 0.1 });
    g.heading = g.target.deg;
    assert.equal(g.lock(), 250);
    assert.equal(g.score, 250);
});

test('signal-flags grades maritime pennant matches', () => {
    const g = byId('signal-flags').create({ mode: 'a', rng: () => 0.2 });
    const expected = `${g.cur.letter} · ${g.cur.name}`;
    assert.equal(g.answer(expected), true);
    assert.equal(g.score, 125);
});

test('sonar-ping confirms contact clicks and completes when all found', () => {
    const g = byId('sonar-ping').create({ mode: 'a', rng: () => 0.3 });
    for (const c of g.contacts) assert.equal(g.click(c.x, c.y), true);
    assert.equal(g.over, true);
});

test('tide-clock awards slack-water bonus at top of dial', () => {
    const g = byId('tide-clock').create({ mode: 'a' });
    g.angle = 0;
    assert.equal(g.act(), 250);
    for (let i = 0; i < 4; i++) g.act();
    assert.equal(g.over, true);
});

test('horizon-gauge accumulates level-flight points when wings stay flat', () => {
    const g = byId('horizon-gauge').create({ mode: 'a', rng: () => 0.5 });
    g.bank = 0; g.vel = 0;
    g.tick(0.5);
    assert.ok(g.score > 0);
});
