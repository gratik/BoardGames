import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/sports/games.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing sports game: ${id}`);
    return g;
}

test('sports catalog has all 5 mini-sports with metadata', () => {
    assert.equal(GAMES.length, 5);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b, `${g.id}: missing games.a / games.b`);
        assert.ok(Array.isArray(g.how) && g.how.length > 0, `${g.id}: missing how[]`);
    }
});

test('table-golf putts across holes and awards stroke bonuses', () => {
    const g = byId('table-golf').create({ mode: 'a' });
    assert.equal(g.shoot(260, 445, 0, -90), true);
    assert.equal(g.strokes, 1);
    for (let i = 0; i < 60; i++) g.tick(0.02);
    assert.ok(g.totalStrokes >= 1);
});

test('pub-darts scores bullseyes and finishes after 9 darts', () => {
    const g = byId('pub-darts').create({ mode: 'a' });
    assert.equal(g.scoreAt(260, 260), 50);
    assert.equal(g.scoreAt(260, 282), 25);
    for (let i = 0; i < 9; i++) g.tap(260, 260);
    assert.equal(g.over, true);
    assert.ok(g.score > 0);
});

test('diner-skittles rolls ball down lane and finishes all frames', () => {
    const g = byId('diner-skittles').create({ mode: 'a' });
    while (!g.over) {
        g.shoot(260, 468, 0, -140);
        for (let i = 0; i < 90; i++) g.tick(0.02);
    }
    assert.equal(g.over, true);
    assert.ok(g.score > 0);
});

test('ring-toss arcs rings and ends after 8 tosses', () => {
    const g = byId('ring-toss').create({ mode: 'a' });
    while (!g.over) {
        g.shoot(260, 468, 0, -110);
        for (let i = 0; i < 60; i++) g.tick(0.02);
    }
    assert.equal(g.over, true);
    assert.equal(g.left, 0);
});

test('derby-hooves sprints to the checkered finish line on taps', () => {
    const g = byId('derby-hooves').create({ mode: 'a', rng: () => 0 });
    let guard = 40;
    while (!g.over && guard-- > 0) g.tap();
    assert.equal(g.over, true);
    assert.ok(g.score > 0);
});
